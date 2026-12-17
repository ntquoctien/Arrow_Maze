using System;
using System.Collections.Generic;
using ArrowMaze.Levels;
using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // Draws the dots arrows leave behind. GridSystem owns occupancy, this only reads it when a board is built.
    public sealed class GridVisualizer : MonoBehaviour
    {
        [SerializeField] private Transform dotsRoot;
        [SerializeField] private bool showGrid=true;
        [Tooltip("Off: dots appear only where an arrow has left. On: cells that never had an arrow show one from the start.")]
        [SerializeField] private bool showEmptyCells=false;
        [Header("Dot")]
        [SerializeField] private Sprite dotSprite;
        [SerializeField] private Material dotMaterial;
        [Tooltip("Diameter in cells.")]
        [SerializeField, Range(.02f,1f)] private float dotSize=.11f;
        [SerializeField] private Color dotColor=new(.42f,.5f,.66f);
        [SerializeField, Range(0f,1f)] private float dotOpacity=.6f;
        [SerializeField] private string sortingLayer="Default";
        [SerializeField] private int sortingOrder=-1;
        [Header("Pop behind a leaving arrow")]
        [SerializeField, Min(1f)] private float popScale=1.7f;
        [SerializeField, Min(0f)] private float popOffset=.2f;
        [SerializeField, Min(0f)] private float popUpDuration=.15f;
        [SerializeField, Min(0f)] private float popDownDuration=.25f;
        [Header("Wave when the board is cleared")]
        [Tooltip("Time for the wave to run from the center to the farthest dot, on any board size.")]
        [SerializeField, Min(0f)] private float waveTravelSeconds=.8f;
        [Tooltip("How long each dot shakes once the wave reaches it.")]
        [SerializeField, Min(.01f)] private float waveShakeSeconds=.6f;
        [Tooltip("Swings of each dot, fading out.")]
        [SerializeField, Min(.5f)] private float waveSwings=2f;
        [SerializeField, Min(1f)] private float waveScale=3f;
        [Tooltip("Distance a dot moves away from the center, in cells.")]
        [SerializeField, Range(0f,.5f)] private float waveOffset=.25f;

        private readonly List<SpriteRenderer> dots=new();
        private Vector2Int size;
        private Vector3 RestScale => Vector3.one*(dotSize/dotSprite.bounds.size.x);

        public void Build(LevelData data,GridSystem grid)
        {
            Clear();
            if(!dotsRoot||!dotSprite){Debug.LogError("Grid visualizer references missing",this);return;}
            size=data.gridDimensions;
            // From the level, not the grid: a restored board has dots where arrows left earlier.
            var arrowCells=new HashSet<Vector2Int>();
            foreach(var arrow in data.arrows)arrowCells.UnionWith(arrow.occupiedPositions);
            for(int i=0;i<size.x*size.y;i++)
            {
                if(i==dots.Count)
                {
                    var created=new GameObject("Dot").AddComponent<SpriteRenderer>();
                    created.transform.SetParent(dotsRoot,false);
                    dots.Add(created);
                }
                var cell=new Vector2Int(i%size.x,i/size.x);
                var dot=dots[i];
                Style(dot);
                dot.transform.localPosition=(Vector2)cell;
                // A dot under an arrow stays hidden until the tail leaves its cell.
                dot.transform.localScale=grid.At(cell) ? Vector3.zero : RestScale;
                dot.gameObject.SetActive(showEmptyCells||arrowCells.Contains(cell));
            }
        }

        public void Clear()
        {
            this.DOKill(); // a wave cut short never reports that it finished
            size=Vector2Int.zero;
            foreach(var dot in dots) if(dot){dot.transform.DOKill();dot.gameObject.SetActive(false);}
        }

        public void Reveal(Vector2Int cell,Vector2Int direction)
        {
            if(cell.x<0||cell.y<0||cell.x>=size.x||cell.y>=size.y)return;
            var dot=dots[cell.y*size.x+cell.x].transform;
            if(!dot.gameObject.activeSelf)return; // a cell on the way out that never had an arrow
            Vector3 rest=(Vector2)cell, peak=rest+(Vector3)(Vector2)direction*popOffset;
            dot.DOKill();
            DOTween.Sequence()
                .Append(dot.DOScale(RestScale*popScale,popUpDuration).SetEase(Ease.OutQuad))
                .Join(dot.DOLocalMove(peak,popUpDuration).SetEase(Ease.OutQuad))
                .Append(dot.DOScale(RestScale,popDownDuration).SetEase(Ease.InOutSine))
                .Join(dot.DOLocalMove(rest,popDownDuration).SetEase(Ease.InOutSine))
                .SetTarget(dot).SetLink(dot.gameObject);
        }

        public void PlayWave(Action finished)
        {
            this.DOKill();
            var middle=(Vector2)(size-Vector2Int.one)*.5f;
            float farthest=Mathf.Max(.5f,middle.magnitude);
            for(int i=0;i<size.x*size.y;i++)dots[i].transform.DOKill();
            float total=waveTravelSeconds+waveShakeSeconds;
            DOVirtual.Float(0,total,total,time=>
            {
                for(int i=0;i<size.x*size.y;i++)
                {
                    if(!dots[i].gameObject.activeSelf)continue;
                    var cell=new Vector2(i%size.x,i/size.x);
                    var away=cell-middle;
                    float age=Mathf.Clamp01((time-waveTravelSeconds*away.magnitude/farthest)/waveShakeSeconds);
                    float swing=Mathf.Sin(age*waveSwings*2*Mathf.PI)*(1-age);
                    dots[i].transform.localPosition=cell+away.normalized*(waveOffset*swing);
                    dots[i].transform.localScale=RestScale*Mathf.Max(0,1+(waveScale-1)*swing);
                }
            }).SetEase(Ease.Linear).SetTarget(this).SetLink(gameObject).OnComplete(()=>finished());
        }

        private void Style(SpriteRenderer dot)
        {
            dot.enabled=showGrid;
            dot.sprite=dotSprite;
            if(dotMaterial)dot.sharedMaterial=dotMaterial;
            dot.color=new Color(dotColor.r,dotColor.g,dotColor.b,dotOpacity);
            dot.sortingLayerName=sortingLayer;
            dot.sortingOrder=sortingOrder;
        }

        private void OnValidate()
        {
            if(!dotSprite)return;
            foreach(var dot in dots)
            {
                if(!dot)continue;
                Style(dot);
                if(dot.transform.localScale!=Vector3.zero)dot.transform.localScale=RestScale;
            }
        }
    }
}
