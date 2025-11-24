using Microsoft.Maui.Graphics;
using System.Numerics;

namespace MyInvader.Models
{
    public enum EnemyShape { ShipA, ShipB, ShipC }

    public class Enemy
    {
        public Vector2 Position { get; set; }
        public float Width { get; set; } = 36;
        public float Height { get; set; } = 24;
        public int HP { get; set; } = 1;
        // store initial HP so points can be calculated when killed
        public int InitialHP { get; set; } = 1;
        public int Points => InitialHP * 10;
        public float Speed { get; set; } = 30; // px/sec
        public EnemyShape Shape { get; set; } = EnemyShape.ShipA;
        public string ModelName { get; set; } = "";
        public bool Alive => Parts != null && Parts.Count > 0;

        // composed of parts (relative offsets)
        public List<Part> Parts { get; set; } = new List<Part>();
    }
}
