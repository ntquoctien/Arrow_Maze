using System.Collections.Generic;
using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // GridSystem follows the source project's grid ownership and head-ray scan.
    public sealed class GridSystem
    {
        private readonly int width, height;
        private readonly Dictionary<Vector2Int, ArrowUnit> owners = new();
        public GridSystem(int width, int height) { this.width=width; this.height=height; }
        public bool Inside(Vector2Int p) => p.x>=0 && p.x<width && p.y>=0 && p.y<height;
        public ArrowUnit At(Vector2Int p) => owners.TryGetValue(p,out var owner) ? owner : null;
        public bool Register(IReadOnlyList<Vector2Int> cells, ArrowUnit arrow)
        {
            var unique=new HashSet<Vector2Int>();
            foreach(var p in cells) if(!Inside(p)||owners.ContainsKey(p)||!unique.Add(p))return false;
            foreach(var p in cells) owners.Add(p,arrow);
            return true;
        }
        public void Remove(IReadOnlyList<Vector2Int> cells, ArrowUnit arrow)
        {
            foreach(var p in cells) if(owners.TryGetValue(p,out var owner)&&owner==arrow)owners.Remove(p);
        }
        public bool Scan(Vector2Int head, Vector2Int direction, out ArrowUnit blocker, out int freeCells)
        {
            blocker=null; freeCells=0;
            if(Mathf.Abs(direction.x)+Mathf.Abs(direction.y)!=1)return false;
            for(var p=head+direction;Inside(p);p+=direction)
            {
                if(owners.TryGetValue(p,out blocker))return false;
                freeCells++;
            }
            blocker=null; return true;
        }
    }
}
