using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // Draws one dot per cell. GridSystem owns occupancy, this only reads it when a board is built.
    public sealed class GridVisualizer : MonoBehaviour
    {
        [SerializeField] private Transform dotsRoot;
        [SerializeField] private bool showGrid=true;
        [Header("Board card")]
        [Tooltip("Sliced sprites resized to the board. The last one is the card, the others show around it as frame and shadow.")]
        [SerializeField] private Transform cardRoot;
        [SerializeField] private SpriteRenderer[] cards;
        [SerializeField, Min(0f)] private float cardPadding=.7f;
        [SerializeField, Min(0f)] private float frameWidth=.08f;
        [Header("Dot")]
        [SerializeField] private Sprite dotSprite;
        [SerializeField] private Material dotMaterial;
        [Tooltip("Diameter in cells.")]
        [SerializeField, Range(.02f,1f)] private float dotSize=.16f;
        [SerializeField] private Color dotColor=new(.42f,.5f,.66f);
        [SerializeField, Range(0f,1f)] private float dotOpacity=.6f;
        [SerializeField] private string sortingLayer="Default";
        [SerializeField] private int sortingOrder=-1;
        [Header("Pop behind a leaving arrow")]
        [SerializeField, Min(1f)] private float popScale=1.7f;
        [SerializeField, Min(0f)] private float popOffset=.2f;
        [SerializeField, Min(0f)] private float popUpDuration=.15f;
        [SerializeField, Min(0f)] private float popDownDuration=.25f;

        private readonly List<SpriteRenderer> dots=new();
        private Vector2Int size;
        private Vector3 RestScale => Vector3.one*(dotSize/dotSprite.bounds.size.x);

        public void Build(Vector2Int dimensions,GridSystem grid)
        {
            Clear();
            if(!dotsRoot||!dotSprite){Debug.LogError("Grid visualizer references missing",this);return;}
            size=dimensions;
            for(int i=0;i<cards.Length;i++)
                cards[i].size=size+Vector2.one*(cardPadding+(i<cards.Length-1 ? frameWidth*2 : 0));
            if(cardRoot)cardRoot.localPosition=(Vector2)(size-Vector2Int.one)*.5f;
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
                dot.gameObject.SetActive(true);
            }
        }

        public void Clear()
        {
            size=Vector2Int.zero;
            foreach(var dot in dots) if(dot){dot.transform.DOKill();dot.gameObject.SetActive(false);}
        }

        public void Reveal(Vector2Int cell,Vector2Int direction)
        {
            if(cell.x<0||cell.y<0||cell.x>=size.x||cell.y>=size.y)return;
            var dot=dots[cell.y*size.x+cell.x].transform;
            Vector3 rest=(Vector2)cell, peak=rest+(Vector3)(Vector2)direction*popOffset;
            dot.DOKill();
            DOTween.Sequence()
                .Append(dot.DOScale(RestScale*popScale,popUpDuration).SetEase(Ease.OutQuad))
                .Join(dot.DOLocalMove(peak,popUpDuration).SetEase(Ease.OutQuad))
                .Append(dot.DOScale(RestScale,popDownDuration).SetEase(Ease.InOutSine))
                .Join(dot.DOLocalMove(rest,popDownDuration).SetEase(Ease.InOutSine))
                .SetTarget(dot).SetLink(dot.gameObject);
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
