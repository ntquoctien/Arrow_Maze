using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using ArrowMaze.Levels;

namespace ArrowMaze.Gameplay
{
    public sealed class ArrowUnit : MonoBehaviour
    {
        [SerializeField] private LineRenderer body;
        [SerializeField] private SpriteRenderer head;
        [SerializeField] private SpriteRenderer burst;
        [SerializeField] private ArrowPaletteSO palette;
        [SerializeField] private float speed=8f;
        [SerializeField] private float bodyWidth=.26f;
        [SerializeField, Min(0)] private float burstDuration=.3f;
        [SerializeField, Min(0)] private float colorRestoreDuration=.2f;
        [Tooltip("Distance from the end of the line to the visible tip, in cells.")]
        [SerializeField] private float tipOffset=.45f;
        [Header("Flash")]
        [SerializeField, Min(.01f)] private float tapFlashSeconds=.18f;
        [SerializeField, Min(.01f)] private float hitFlashSeconds=.4f;
        [SerializeField, Min(1)] private int hitFlashCount=2;
        [Tooltip("How far the color moves toward white at the peak.")]
        [SerializeField, Range(0,1)] private float flashBrightness=.5f;
        [Tooltip("Extra thickness of the line and head at the peak.")]
        [SerializeField, Range(0,1)] private float flashScale=.3f;
        private readonly List<Vector2Int> cells=new();
        private readonly List<Vector3> track=new();
        private readonly List<float> distances=new();
        private readonly List<float> cellArcs=new(); // tail first
        private GridSystem grid;
        private float pathLength, travel;
        private Vector2Int direction;
        private Color baseColor, currentColor;
        private Vector3 headScale;
        private float glow; // 0 at rest, 1 at the peak of a flash
        private const float TailLag=.25f; // cells the tail clears before its dot shows
        private const float CornerRadius=.3f;
        private const int CornerSteps=8; // even, so the middle step is the cell center
        public bool IsMoving { get; private set; }
        public int Index { get; private set; } // position in LevelData.arrows
        public bool WasBlocked { get; private set; }
        public IReadOnlyList<Vector2Int> Cells => cells;
        public Vector2Int Direction => direction;
        public event Action<ArrowUnit,bool> MotionFinished;
        public event Action<Vector2Int,Vector2Int> TailLeftCell;
        public event Action<bool> Hit; // at the moment of contact, true when it costs a heart

        public bool Initialize(ArrowDefinition definition, GridSystem board, int index, bool wasBlocked)
        {
            Index=index;WasBlocked=wasBlocked;
            if(!body||!head||!burst||!palette||palette.arrowColors.Length==0||definition==null||definition.occupiedPositions==null||definition.occupiedPositions.Count<2)return false;
            cells.Clear(); cells.AddRange(definition.occupiedPositions);
            for (int i = 1; i < cells.Count; i++)
                if ((cells[i] - cells[i - 1]).sqrMagnitude != 1) return false;
            direction=cells[0]-cells[1]; grid=board;
            if(Mathf.Abs(direction.x)+Mathf.Abs(direction.y)!=1 || !grid.Register(cells,this))return false;
            // Index comes from LevelData, so a restored board keeps its colors.
            baseColor=palette.Resolve(index, definition.arrowColor);
            headScale=head.transform.localScale;
            SetColor(wasBlocked ? palette.blockedColor : baseColor);
            burst.gameObject.SetActive(false);
            body.startWidth=body.endWidth=bodyWidth;
            BuildTrack(); Render(0);return true;
        }

        private void SetColor(Color color)
        {
            currentColor=color;
            body.startColor=body.endColor=head.color=Color.Lerp(color,Color.white,flashBrightness*glow);
        }

        // Grows from the tail to the head. Hidden until the delay is over.
        public void Appear(float delay,float seconds,Ease ease)
        {
            body.enabled=head.enabled=false;
            DOVirtual.Float(.15f,pathLength,seconds,end=>
            {
                body.enabled=head.enabled=true;
                Draw(0,end);
            }).SetDelay(delay).SetEase(ease).SetTarget(body).SetLink(gameObject);
        }

        public void FlashTap() => Flash(tapFlashSeconds,1);

        // A new flash replaces the one still running.
        private void Flash(float seconds,int count)
        {
            DOTween.Kill(head);
            DOVirtual.Float(0,count,seconds,t=>
            {
                glow=Mathf.Abs(Mathf.Sin(t*Mathf.PI));
                body.startWidth=body.endWidth=bodyWidth*(1+flashScale*glow);
                head.transform.localScale=headScale*(1+flashScale*glow);
                SetColor(currentColor);
            }).SetEase(Ease.Linear).SetTarget(head).SetLink(gameObject);
        }

        // The arrow turns red where it hits and stays red until its path is clear. The blocking arrow keeps its color.
        private void ShowHit()
        {
            SetColor(palette.blockedColor);
            Flash(hitFlashSeconds,hitFlashCount);
            var mark=burst.transform;
            mark.DOKill();
            mark.localPosition=head.transform.localPosition+new Vector3(direction.x,direction.y)*tipOffset;
            mark.localScale=Vector3.one*.5f;
            burst.color=Color.white;
            burst.gameObject.SetActive(true);
            DOTween.Sequence()
                .Append(mark.DOScale(1,burstDuration).SetEase(Ease.OutQuad))
                .Join(DOVirtual.Float(1,0,burstDuration,a=>burst.color=new Color(1,1,1,a)).SetEase(Ease.InQuad))
                .OnComplete(()=>burst.gameObject.SetActive(false))
                .SetTarget(mark).SetLink(gameObject);
        }

        private void RestoreColor() =>
            DOVirtual.Color(currentColor,baseColor,colorRestoreDuration,SetColor).SetTarget(this).SetLink(gameObject);

        private void BuildTrack()
        {
            track.Clear();distances.Clear();cellArcs.Clear();pathLength=0;
            var vertices=new List<Vector3>();
            for(int i=cells.Count-1;i>=0;i--)vertices.Add(new Vector3(cells[i].x,cells[i].y,0));
            Add(vertices[0]);cellArcs.Add(0);
            for(int i=1;i<vertices.Count-1;i++)
            {
                var prev=vertices[i-1];var corner=vertices[i];var next=vertices[i+1];
                if(Vector3.Cross(corner-prev,next-corner).sqrMagnitude<.001f){Add(corner);cellArcs.Add(distances[distances.Count-1]);continue;}
                var a=corner-(corner-prev).normalized*CornerRadius;var b=corner+(next-corner).normalized*CornerRadius;
                Add(a);
                for(int j=1;j<=CornerSteps;j++){float t=j/(float)CornerSteps;Add((1-t)*(1-t)*a+2*(1-t)*t*corner+t*t*b);if(j==CornerSteps/2)cellArcs.Add(distances[distances.Count-1]);}
            }
            Add(vertices[vertices.Count-1]);
            pathLength=distances[distances.Count-1];cellArcs.Add(pathLength);
            Add(vertices[vertices.Count-1]+new Vector3(direction.x,direction.y,0)*1000f);
        }
        private void Add(Vector3 p)
        {
            if(track.Count>0 && Vector3.Distance(track[track.Count-1],p)<.0001f)return;
            float d=track.Count==0?0:distances[distances.Count-1]+Vector3.Distance(track[track.Count-1],p);
            track.Add(p);distances.Add(d);
        }
        private Vector3 Sample(float distance)
        {
            distance=Mathf.Clamp(distance,0,distances[distances.Count-1]);
            for(int i=1;i<distances.Count;i++)
                if(distance<=distances[i])return Vector3.Lerp(track[i-1],track[i],Mathf.InverseLerp(distances[i-1],distances[i],distance));
            return track[track.Count-1];
        }
        private void Render(float amount) => Draw(amount,pathLength+amount);
        private void Draw(float start,float end)
        {
            var points=new List<Vector3>{Sample(start)};
            for(int i=1;i<distances.Count;i++) if(distances[i]>start&&distances[i]<end)points.Add(track[i]);
            points.Add(Sample(end));body.positionCount=points.Count;body.SetPositions(points.ToArray());
            var tip=Sample(end);var forward=(tip-Sample(Mathf.Max(0,end-.12f))).normalized;
            if(forward.sqrMagnitude<.001f)forward=new Vector3(direction.x,direction.y);
            head.transform.localPosition=tip;
            head.transform.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(forward.y,forward.x)*Mathf.Rad2Deg);
        }

        public bool TryMove()
        {
            if(IsMoving||grid==null)return false;
            DOTween.Complete(body); // a move always starts from the full arrow
            bool clear=grid.Scan(cells[0],direction,out _,out int free);
            bool firstBlocked=!clear&&!WasBlocked;
            if(clear&&WasBlocked)RestoreColor();
            if(!clear)WasBlocked=true;
            IsMoving=true;
            if(clear)grid.Remove(cells,this);
            StartCoroutine(Animate(clear,free,firstBlocked));
            return firstBlocked;
        }
        private IEnumerator Animate(bool clear,int free,bool costsHeart)
        {
            if(clear)
            {
                int ahead=gridDistance(),left=0;
                float target=pathLength+Mathf.Max(ahead,2)+1;
                while(travel<target)
                {
                    // The view can be wider than the board, so the whole arrow keeps going until it is off screen.
                    target=Mathf.Max(target,pathLength+ViewDistance());
                    travel=Mathf.Min(target,travel+speed*Time.deltaTime);Render(travel);
                    for(;left<cells.Count+ahead&&travel>=CellArc(left)+TailLag;left++)
                        TailLeftCell?.Invoke(CellAt(left),CellAt(left+1)-CellAt(left));
                    yield return null;
                }
            }
            else
            {
                float target=Mathf.Max(.12f,free+.42f);
                float t=0;float duration=Mathf.Clamp(target/speed,.08f,.24f);
                while(t<duration){t+=Time.deltaTime;Render(target*Mathf.Clamp01(t/duration));yield return null;}
                ShowHit();Hit?.Invoke(costsHeart);
                t=0;duration*=1.4f;
                while(t<duration){t+=Time.deltaTime;Render(target*(1-Mathf.Clamp01(t/duration)));yield return null;}
                Render(0);
            }
            IsMoving=false; MotionFinished?.Invoke(this,clear);
        }
        // Index runs from the tail through the head, then along the straight exit path.
        private Vector2Int CellAt(int i) => i<cells.Count ? cells[cells.Count-1-i] : cells[0]+direction*(i-cells.Count+1);
        private float CellArc(int i) => i<cells.Count ? cellArcs[i] : pathLength+i-cells.Count+1;
        // Distance from the head's cell to just past the camera's visible edge, along the exit direction, in cells.
        private float ViewDistance()
        {
            var cam=Camera.main;
            if(!cam||!cam.orthographic)return 0;
            var world=new Vector3(cells[0].x,cells[0].y); // the line is drawn in world space, one unit per cell
            float halfH=cam.orthographicSize,halfW=halfH*cam.aspect;
            var c=cam.transform.position;
            float edge=direction.x>0?c.x+halfW-world.x:direction.x<0?world.x-(c.x-halfW):direction.y>0?c.y+halfH-world.y:world.y-(c.y-halfH);
            return Mathf.Max(0,edge)+tipOffset+1;
        }
        private int gridDistance()
        {
            int n=0;for(var p=cells[0]+direction;grid.Inside(p);p+=direction)n++;return n;
        }
    }
}
