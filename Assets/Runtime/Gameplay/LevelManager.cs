using System;
using System.Collections.Generic;
using ArrowMaze.Foundation;
using ArrowMaze.Levels;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArrowMaze.Gameplay
{
    public enum GameplayState { Loading, Playing, ReviveOffer, Won, Lost }
    public sealed class LevelManager : MonoBehaviour
    {
        [SerializeField] private LevelService levelService;
        [SerializeField] private ArrowUnit arrowPrefab;
        [SerializeField] private Transform arrowRoot;
        [SerializeField] private Camera boardCamera;
        [SerializeField] private GridVisualizer gridVisualizer;
        [SerializeField] private float dragThresholdPixels=12f;
        [Tooltip("UI area left free for the board. The camera fits any board size inside it.")]
        [SerializeField] private RectTransform boardArea;
        [SerializeField, Min(0)] private float boardMargin=1f;
        [Header("Revive")]
        [SerializeField, Min(1)] private float reviveSeconds=10;
        [SerializeField, Range(1,BoardSave.MaxHearts)] private int reviveHearts=1;
        [SerializeField, Min(0)] private int maxRevives=1;
        private Rect fittedArea;
        private readonly Vector3[] corners=new Vector3[4];
        private int pointerId;
        private float acceptTapAt;
        private readonly List<RaycastResult> hits=new();
        private readonly List<ArrowUnit> arrows=new();
        private GridSystem grid;
        private Vector2 downPosition;
        private bool pointerDown;
        private ArrowUnit pendingTap;
        private int moving, active;
        private BoardSave session; // live state of this attempt, changed only when a move is confirmed
        public GameplayState State { get; private set; } = GameplayState.Loading;
        public int Hearts => session?.hearts ?? 0;
        public bool TutorialDone => session is { tutorialDone: true };
        public int Remaining => active;
        public bool Restoring { get; private set; } // true while a saved attempt is being reopened
        public float ReviveSeconds => reviveSeconds;
        public int ReviveHearts => reviveHearts;
        // Real time, so leaving the app or changing Time.timeScale cannot stretch the offer.
        public float ReviveSecondsLeft => session==null ? 0 :
            Mathf.Clamp((session.reviveDeadlineUtc-UtcNow)/1000f,0,reviveSeconds);
        private static long UtcNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        public event Action<int,LevelData> BoardReady;
        public event Action<int> HeartsChanged;
        public event Action<ArrowUnit> ArrowBlocked;
        public event Action<bool> ArrowHit; // at contact, true when a heart is lost. ArrowBlocked fires at the tap.
        public event Action<ArrowUnit> ArrowFreed;
        public event Action ReviveOffered;
        public event Action Revived;
        public event Action LevelWon;
        public event Action LevelLost;

        private void OnEnable()
        {
            if(levelService)levelService.LevelLoaded+=OnLevelLoaded;
        }
        private void OnDisable()
        {
            if(levelService)levelService.LevelLoaded-=OnLevelLoaded;
            SaveSession();
            ClearBoard();
        }
        private void OnApplicationPause(bool paused) { if(paused)SaveSession(); }
        // Moves already save themselves. Won boards are never written back.
        private void SaveSession()
        {
            if(State is GameplayState.Playing or GameplayState.ReviveOffer or GameplayState.Lost)Progress.SaveBoard(session);
        }
        private void OnLevelLoaded(int index,LevelData data)
        {
            ClearBoard();State=GameplayState.Loading;
            // Ignore a second press where a popup button just disappeared.
            acceptTapAt=Time.unscaledTime+.3f;
            if(!data||!arrowPrefab||!arrowRoot||!boardCamera||!boardArea){Debug.LogError("Gameplay references missing",this);return;}
            grid=new GridSystem(data.gridDimensions.x,data.gridDimensions.y);
            var saved=Progress.LoadBoard(data);
            session=saved ?? BoardSave.New(data);
            for(int i=0;i<data.arrows.Count;i++)
            {
                if(session.removed.Contains(i))continue;
                var unit=Instantiate(arrowPrefab,arrowRoot);
                if(!unit.Initialize(data.arrows[i],grid,i,session.penalized.Contains(i))){Destroy(unit.gameObject);ClearBoard();Debug.LogError("Invalid or overlapping arrow",this);return;}
                unit.MotionFinished+=OnMotionFinished;unit.Hit+=OnHit;if(gridVisualizer)unit.TailLeftCell+=gridVisualizer.Reveal;arrows.Add(unit);
            }
            active=arrows.Count;
            if(active==0){ClearBoard();Debug.LogError("Empty board",this);return;}
            if(gridVisualizer)gridVisualizer.Build(data.gridDimensions,grid);
            if(saved==null)Progress.SaveBoard(session);
            Fit(data.gridDimensions);
            BoardReady?.Invoke(index,data);
            // Input opens last. A lost attempt stays lost until Replay, and an offer keeps its old deadline.
            Restoring=true;
            if(session.status==BoardStatus.Lost)Lose();
            else if(session.status==BoardStatus.ReviveOffer)
            {
                if(ReviveSecondsLeft>0){State=GameplayState.ReviveOffer;ReviveOffered?.Invoke();}
                else Lose();
            }
            else State=GameplayState.Playing;
            Restoring=false;
            ReleaseWaiting(); // the app may have closed before a freed arrow left
        }
        // The canvas is an overlay, so its world corners are screen pixels.
        private Rect AreaOnScreen()
        {
            boardArea.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }
        private void Fit(Vector2Int dimensions)
        {
            fittedArea=AreaOnScreen();
            boardCamera.orthographic=true;
            boardCamera.orthographicSize=Screen.height*.5f*Mathf.Max(
                (dimensions.x+boardMargin)/Mathf.Max(1,fittedArea.width),(dimensions.y+boardMargin)/Mathf.Max(1,fittedArea.height));
            var size=boardCamera.orthographicSize;
            var center=fittedArea.center-new Vector2(Screen.width,Screen.height)*.5f;
            boardCamera.transform.position=new Vector3((dimensions.x-1)*.5f-center.x*2*size/Screen.height,
                (dimensions.y-1)*.5f-center.y*2*size/Screen.height,-10);
        }
        private void ClearBoard()
        {
            pointerDown=false;pendingTap=null;moving=0;active=0;grid=null;
            foreach(var arrow in arrows) if(arrow){arrow.MotionFinished-=OnMotionFinished;arrow.Hit-=OnHit;Destroy(arrow.gameObject);}
            arrows.Clear();
            if(gridVisualizer)gridVisualizer.Clear();
        }
        public void Replay()
        {
            Progress.ClearBoard();
            if(levelService)levelService.ReloadCurrentLevel();
        }
        public bool Revive()
        {
            if(State!=GameplayState.ReviveOffer||ReviveSecondsLeft<=0)return false;
            session.hearts=reviveHearts;
            session.reviveUsedCount++;
            session.reviveDeadlineUtc=0;
            session.status=BoardStatus.Playing;
            State=GameplayState.Playing;
            acceptTapAt=Time.unscaledTime+.3f;
            SaveSession();
            HeartsChanged?.Invoke(Hearts);
            Revived?.Invoke();
            ReleaseWaiting();
            return true;
        }
        // Blocked arrows wait in red, in the order they were tapped. The first one with a clear path leaves,
        // and the end of its motion calls this again, so a chain runs one arrow at a time.
        private bool ReleaseWaiting()
        {
            foreach(var index in session.penalized)
            {
                var unit=arrows.Find(a=>a.Index==index);
                if(unit && grid.Scan(unit.Cells[0],unit.Direction,out _,out _))return TryArrow(unit);
            }
            return false;
        }
        private void StartOffer()
        {
            session.status=BoardStatus.ReviveOffer;
            session.reviveDeadlineUtc=UtcNow+(long)(reviveSeconds*1000);
        }
        private void Lose()
        {
            session.status=BoardStatus.Lost;
            session.reviveDeadlineUtc=0;
            State=GameplayState.Lost;
            SaveSession();
            LevelLost?.Invoke();
        }
        public bool TryArrow(ArrowUnit unit)
        {
            if(State!=GameplayState.Playing||moving!=0||!unit||unit.IsMoving||!arrows.Contains(unit)||Hearts<=0)return false;
            bool blocked= !grid.Scan(unit.Cells[0],unit.Direction,out _,out _);
            bool firstBlocked=unit.TryMove();
            moving++;
            if(firstBlocked)
            {
                session.penalized.Add(unit.Index);
                if(--session.hearts<=0)
                {
                    if(session.reviveUsedCount<maxRevives)StartOffer();
                    else session.status=BoardStatus.Lost;
                }
            }
            else if(!blocked)
            {
                session.tutorialDone=true;
                // The last arrow stays in the save until the win itself is recorded.
                if(active>1)session.removed.Add(unit.Index);
            }
            // Saved before the animation, so a killed app loses nothing.
            if(firstBlocked||!blocked)SaveSession();
            if(blocked)
            {
                if(firstBlocked)HeartsChanged?.Invoke(Hearts);
                ArrowBlocked?.Invoke(unit);
            }
            else ArrowFreed?.Invoke(unit); // TryMove has already released the grid cells.
            return true;
        }
        private void OnHit(bool costsHeart) => ArrowHit?.Invoke(costsHeart);
        private void OnMotionFinished(ArrowUnit unit,bool escaped)
        {
            moving=Mathf.Max(0,moving-1);
            if(escaped){active--;arrows.Remove(unit);Destroy(unit.gameObject);}
            else pendingTap=null;
            if(active==0)
            {
                State=GameplayState.Won;levelService.CompleteLevel();Progress.SaveCompletedLevel(levelService);LevelWon?.Invoke();
            }
            else if(moving==0 && Hearts<=0)
            {
                if(session.status!=BoardStatus.ReviveOffer){Lose();return;}
                StartOffer(); // the countdown starts when the popup shows, not at the tap
                State=GameplayState.ReviveOffer;
                SaveSession();
                ReviveOffered?.Invoke();
            }
            else if(escaped && !ReleaseWaiting()) // a buffered tap goes after the queue
            {
                var next=pendingTap;
                pendingTap=null;
                TryArrow(next);
            }
        }
        public bool TryHint(out Vector2 screenPoint)
        {
            foreach(var arrow in arrows)
                if(!arrow.IsMoving && grid.Scan(arrow.Cells[0],arrow.Direction,out _,out _))
                {
                    screenPoint=boardCamera.WorldToScreenPoint((Vector2)arrow.Cells[0]);
                    return true;
                }
            screenPoint=default;
            return false;
        }

        private bool OverUI(Vector2 position)
        {
            var events=EventSystem.current;
            if(!events)return false;
            events.RaycastAll(new PointerEventData(events){position=position},hits);
            return hits.Count>0;
        }

        private ArrowUnit Pick(Vector2 position)
        {
            Vector2 point=boardCamera.ScreenToWorldPoint(position);
            var cell=Vector2Int.RoundToInt(point);
            var closest=grid.At(cell);
            if(closest)return closest;
            float pixels=Screen.dpi>0 ? Screen.dpi*.08f : 28f;
            float radius=Mathf.Min(1.25f,pixels*2*boardCamera.orthographicSize/Screen.height);
            float best=radius*radius;
            for(int x=-2;x<=2;x++)
            for(int y=-2;y<=2;y++)
            {
                var candidate=cell+new Vector2Int(x,y);
                var owner=grid.At(candidate);
                if(!owner)continue;
                var delta=point-candidate;
                var distance=new Vector2(Mathf.Max(0,Mathf.Abs(delta.x)-.5f),
                    Mathf.Max(0,Mathf.Abs(delta.y)-.5f)).sqrMagnitude;
                if(distance<best){best=distance;closest=owner;}
            }
            return closest;
        }

        private void Update()
        {
            if(grid!=null && AreaOnScreen()!=fittedArea)
                Fit(levelService.CurrentLevel.gridDimensions);
            if(State==GameplayState.ReviveOffer && ReviveSecondsLeft<=0)Lose();
            if(State!=GameplayState.Playing || (moving!=0 && levelService.CurrentLevelIndex!=0) || Input.touchCount>1)
            {
                pointerDown=false;
                return;
            }

            if(Input.touchCount==1)
            {
                var touch=Input.GetTouch(0);
                if(touch.phase==TouchPhase.Canceled){pointerDown=false;return;}
                Pointer(touch.position,touch.fingerId,touch.phase==TouchPhase.Began,touch.phase==TouchPhase.Ended);
            }
            else if(!Application.isMobilePlatform)
                Pointer(Input.mousePosition,-1,Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0));
            else pointerDown=false;
        }

        private void Pointer(Vector2 position,int id,bool began,bool ended)
        {
            if(began)
            {
                pointerId=id;
                downPosition=position;
                pointerDown=Time.unscaledTime>=acceptTapAt && !OverUI(position);
            }
            if(!pointerDown)return;
            if(pointerId!=id || (position-downPosition).sqrMagnitude>dragThresholdPixels*dragThresholdPixels)
                pointerDown=false;
            if(!ended || !pointerDown)return;
            pointerDown=false;
            if(OverUI(position))return;
            var target=Pick(downPosition);
            if(moving==0) TryArrow(target);
            // Buffer one clear tutorial tap without running two animations together.
            else if(levelService.CurrentLevelIndex==0 && !pendingTap && target && !target.IsMoving &&
                    grid.Scan(target.Cells[0],target.Direction,out _,out _))
                pendingTap=target;
        }
    }
}

