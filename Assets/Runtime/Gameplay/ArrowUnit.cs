using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ArrowMaze.Levels;

namespace ArrowMaze.Gameplay
{
    public sealed class ArrowUnit : MonoBehaviour
    {
        [SerializeField] private LineRenderer body;
        [SerializeField] private LineRenderer head;
        [SerializeField] private float speed=8f;
        [SerializeField] private float bodyWidth=.19f;
        private readonly List<Vector2Int> cells=new();
        private readonly List<Vector3> track=new();
        private readonly List<float> distances=new();
        private readonly List<float> cellArcs=new(); // tail first
        private GridSystem grid;
        private float pathLength, travel;
        private Vector2Int direction;
        private const float TailLag=.25f; // cells the tail clears before its dot shows
        public bool IsMoving { get; private set; }
        public int Index { get; private set; } // position in LevelData.arrows
        public bool WasBlocked { get; private set; }
        public IReadOnlyList<Vector2Int> Cells => cells;
        public Vector2Int Direction => direction;
        public event Action<ArrowUnit,bool> MotionFinished;
        public event Action<Vector2Int,Vector2Int> TailLeftCell;

        public bool Initialize(ArrowDefinition definition, GridSystem board, int index, bool wasBlocked)
        {
            Index=index;WasBlocked=wasBlocked;
            if(!body||!head||definition==null||definition.occupiedPositions==null||definition.occupiedPositions.Count<2)return false;
            cells.Clear(); cells.AddRange(definition.occupiedPositions);
            for (int i = 1; i < cells.Count; i++)
                if ((cells[i] - cells[i - 1]).sqrMagnitude != 1) return false;
            direction=cells[0]-cells[1]; grid=board;
            if(Mathf.Abs(direction.x)+Mathf.Abs(direction.y)!=1 || !grid.Register(cells,this))return false;
            Color.RGBToHSV(definition.arrowColor, out float hue, out float saturation, out float brightness);
            if (hue > .55f && hue < .75f) saturation = Mathf.Min(saturation, .6f);
            var visibleColor=Color.HSVToRGB(hue,saturation,Mathf.Max(brightness,.8f));
            visibleColor.a=definition.arrowColor.a;
            body.startColor=body.endColor=visibleColor;
            head.startColor=head.endColor=visibleColor;
            body.startWidth=body.endWidth=bodyWidth;head.startWidth=head.endWidth=bodyWidth;
            BuildTrack(); Render(0);return true;
        }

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
                var a=corner-(corner-prev).normalized*.2f;var b=corner+(next-corner).normalized*.2f;
                Add(a);
                for(int j=1;j<=4;j++){float t=j/4f;Add((1-t)*(1-t)*a+2*(1-t)*t*corner+t*t*b);if(j==2)cellArcs.Add(distances[distances.Count-1]);}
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
        private void Render(float amount)
        {
            float start=amount,end=pathLength+amount;
            var points=new List<Vector3>{Sample(start)};
            for(int i=1;i<distances.Count;i++) if(distances[i]>start&&distances[i]<end)points.Add(track[i]);
            points.Add(Sample(end));body.positionCount=points.Count;body.SetPositions(points.ToArray());
            var tip=Sample(end);var forward=(tip-Sample(Mathf.Max(0,end-.12f))).normalized;
            if(forward.sqrMagnitude<.001f)forward=new Vector3(direction.x,direction.y);
            var side=new Vector3(-forward.y,forward.x,0);
            head.positionCount=3;head.SetPositions(new[]{tip-forward*.34f+side*.26f,tip,tip-forward*.34f-side*.26f});
        }

        public bool TryMove()
        {
            if(IsMoving||grid==null)return false;
            bool clear=grid.Scan(cells[0],direction,out _,out int free);
            bool firstBlocked=!clear&&!WasBlocked;
            if(!clear)WasBlocked=true;
            IsMoving=true;
            if(clear)grid.Remove(cells,this);
            StartCoroutine(Animate(clear,free));
            return firstBlocked;
        }
        private IEnumerator Animate(bool clear,int free)
        {
            if(clear)
            {
                int ahead=gridDistance(),left=0;
                float target=pathLength+Mathf.Max(ahead,2)+1;
                while(travel<target)
                {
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
                t=0;duration*=1.4f;
                while(t<duration){t+=Time.deltaTime;Render(target*(1-Mathf.Clamp01(t/duration)));yield return null;}
                Render(0);
            }
            IsMoving=false; MotionFinished?.Invoke(this,clear);
        }
        // Index runs from the tail through the head, then along the straight exit path.
        private Vector2Int CellAt(int i) => i<cells.Count ? cells[cells.Count-1-i] : cells[0]+direction*(i-cells.Count+1);
        private float CellArc(int i) => i<cells.Count ? cellArcs[i] : pathLength+i-cells.Count+1;
        private int gridDistance()
        {
            int n=0;for(var p=cells[0]+direction;grid.Inside(p);p+=direction)n++;return n;
        }
    }
}
