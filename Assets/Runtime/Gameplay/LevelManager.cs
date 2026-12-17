using System;
using System.Collections.Generic;
using ArrowMaze.Foundation;
using ArrowMaze.Levels;
using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Gameplay
{
    public enum GameplayState { Loading, Playing, ReviveOffer, Won, Lost }
    public sealed class LevelManager : MonoBehaviour
    {
        [SerializeField] private LevelService levelService;
        [SerializeField] private ArrowUnit arrowPrefab;
        [SerializeField] private Transform arrowRoot;
        [SerializeField] private BoardCameraController boardView;
        [SerializeField] private GridVisualizer gridVisualizer;
        [Header("Revive")]
        [SerializeField, Min(1)] private float reviveSeconds=10;
        [SerializeField, Range(1,BoardSave.MaxHearts)] private int reviveHearts=1;
        [SerializeField, Min(0)] private int maxRevives=1;
        [Header("Arrows appear when a level starts")]
        [Tooltip("Wait between one arrow and the next.")]
        [SerializeField, Min(0)] private float introStagger=.06f;
        [Tooltip("The wait shrinks on big boards so that the last arrow starts by this time.")]
        [SerializeField, Min(0)] private float introMaxStagger=.9f;
        [SerializeField, Min(.01f)] private float introArrowSeconds=.4f;
        [SerializeField] private Ease introEase=Ease.OutCubic;
        private bool introPlaying;
        private float acceptTapAt;
        private readonly List<ArrowUnit> arrows=new();
        private GridSystem grid;
        private ArrowUnit pendingTap;
        private int moving, active;
        private LevelData shown; // board the camera last framed
        private BoardSave session; // live state of this attempt, changed only when a move is confirmed
        public GameplayState State { get; private set; } = GameplayState.Loading;
        public int Hearts => session?.hearts ?? 0;
        private bool TutorialDone => session is { tutorialDone: true };
        public int Remaining => active; // an arrow counts until it has left the board
        // Arrows a tap would free right now. Waiting arrows are left out: they leave on their own.
        public int AvailableMoves
        {
            get
            {
                int count=0;
                foreach(var arrow in arrows)
                    if(!arrow.IsMoving && !session.penalized.Contains(arrow.Index) && grid.Scan(arrow.Cells[0],arrow.Direction,out _,out _))count++;
                return count;
            }
        }
        public float ReviveSeconds => reviveSeconds;
        public int ReviveHearts => reviveHearts;
        // Real time, so leaving the app or changing Time.timeScale cannot stretch the offer.
        public float ReviveSecondsLeft => session==null ? 0 :
            Mathf.Clamp((session.reviveDeadlineUtc-UtcNow)/1000f,0,reviveSeconds);
        // A level tested from the editor never reads or writes progress. No Unity null check: OnDisable needs this while the scene unloads.
        private bool Persists => levelService?.IsCampaignLevel == true;
        private static long UtcNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        public event Action<int,LevelData> BoardReady;
        public event Action<int> HeartsChanged;
        public event Action<ArrowUnit> ArrowTapped; // the player's own tap, never an arrow leaving the queue
        public event Action<ArrowUnit> ArrowBlocked;
        public event Action<bool> ArrowHit; // at contact, true when a heart is lost. ArrowBlocked fires at the tap.
        public event Action<ArrowUnit> ArrowFreed;
        public event Action ArrowEscaped; // off the board, Remaining is already lower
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
            if(Persists && State is GameplayState.Playing or GameplayState.ReviveOffer or GameplayState.Lost)Progress.SaveBoard(session);
        }
        private void OnLevelLoaded(int index,LevelData data)
        {
            ClearBoard();State=GameplayState.Loading;
            // Ignore a second press where a popup button just disappeared.
            acceptTapAt=Time.unscaledTime+.3f;
            if(!data||!arrowPrefab||!arrowRoot||!boardView||!boardView.IsReady){Debug.LogError("Gameplay references missing",this);return;}
            grid=new GridSystem(data.gridDimensions.x,data.gridDimensions.y);
            var saved=Persists ? Progress.LoadBoard(data) : null;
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
            if(gridVisualizer)gridVisualizer.Build(data,grid);
            if(Persists && saved==null)Progress.SaveBoard(session);
            boardView.Show(data.gridDimensions,data==shown);
            shown=data;
            BoardReady?.Invoke(index,data);
            State=GameplayState.Playing; // input opens last
            PlayIntro();
        }
        private void PlayIntro()
        {
            introPlaying=true;
            float step=Mathf.Min(introStagger,introMaxStagger/Mathf.Max(1,arrows.Count-1));
            for(int i=0;i<arrows.Count;i++)arrows[i].Appear(step*i,introArrowSeconds,introEase);
            DOVirtual.DelayedCall(step*(arrows.Count-1)+introArrowSeconds,()=>
            {
                introPlaying=false;
                ReleaseWaiting(); // the app may have closed before a freed arrow left
            },false).SetTarget(this).SetLink(gameObject);
        }
        private void ClearBoard()
        {
            this.DOKill();introPlaying=false;
            pendingTap=null;moving=0;active=0;grid=null;
            foreach(var arrow in arrows) if(arrow){arrow.MotionFinished-=OnMotionFinished;arrow.Hit-=OnHit;Destroy(arrow.gameObject);}
            arrows.Clear();
            if(gridVisualizer)gridVisualizer.Clear();
        }
        public void Replay()
        {
            if(Persists)Progress.ClearBoard();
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
            if(escaped){active--;arrows.Remove(unit);Destroy(unit.gameObject);ArrowEscaped?.Invoke();}
            else pendingTap=null;
            if(active==0)
            {
                State=GameplayState.Won;levelService.CompleteLevel();if(Persists)Progress.SaveCompletedLevel(levelService);LevelWon?.Invoke();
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
        // Runs after the win is saved. Loading a board or leaving the scene cancels it, and finished is never called.
        public void PlayWinWave(Action finished)
        {
            boardView.ResetView(); // the whole wave is visible even if the player had zoomed in
            if(gridVisualizer)gridVisualizer.PlayWave(finished);
            else finished();
        }
        // The tutorial shows until the first arrow is freed.
        public bool InTutorial => levelService.CurrentLevelIndex==0 && !TutorialDone;
        public bool TryHint(out Vector2 screenPoint)
        {
            screenPoint=default;
            return !introPlaying && HintArrow(out screenPoint);
        }
        private ArrowUnit HintArrow(out Vector2 screenPoint)
        {
            foreach(var arrow in arrows)
            {
                if(arrow.IsMoving || !grid.Scan(arrow.Cells[0],arrow.Direction,out _,out _))continue;
                screenPoint=boardView.WorldToScreen(arrow.Cells[0]);
                if(boardView.InView(screenPoint))return arrow;
            }
            screenPoint=default;
            return null;
        }

        private ArrowUnit Pick(Vector2 point)
        {
            var cell=Vector2Int.RoundToInt(point);
            var closest=grid.At(cell);
            if(closest)return closest;
            float pixels=Screen.dpi>0 ? Screen.dpi*.08f : 28f;
            float radius=Mathf.Min(1.25f,pixels*boardView.UnitsPerPixel);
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
            if(State==GameplayState.ReviveOffer && ReviveSecondsLeft<=0)Lose();
            // The camera stays free while an arrow moves. Taps do not, except for the buffered tutorial tap.
            bool tapsOpen=!introPlaying && (moving==0 || levelService.CurrentLevelIndex==0) && Time.unscaledTime>=acceptTapAt;
            if(boardView && boardView.ReadTap(State==GameplayState.Playing,tapsOpen,out var point))Tap(point);
        }

        private void Tap(Vector2 point)
        {
            var target=Pick(point);
            if(InTutorial && target!=HintArrow(out _))return; // only the arrow under the hand
            if(moving==0)
            {
                if(TryArrow(target))ArrowTapped?.Invoke(target);
            }
            // Buffer one clear tutorial tap without running two animations together.
            else if(levelService.CurrentLevelIndex==0 && !pendingTap && target && !target.IsMoving &&
                    grid.Scan(target.Cells[0],target.Direction,out _,out _))
            {
                pendingTap=target;
                ArrowTapped?.Invoke(target);
            }
        }
    }
}
