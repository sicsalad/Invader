using System.Numerics;
using Microsoft.Maui.Graphics;
using System.Collections.Generic;

namespace MyInvader.Models
{
    public class Part
    {
        // Offset from entity center
        public Vector2 Offset { get; set; }
        public float Width { get; set; } = 10;
        public float Height { get; set; } = 10;
        // part hit points: part is destroyed when HP <= 0
        public int HP { get; set; } = 1;
        // Level/tier of the part (from model grid value). May be used for coloring/behavior.
        public int Level { get; set; } = 1;
        // Optional bitmap name for future sprite rendering
        public string? Bitmap { get; set; }
        // Arbitrary metadata for future extensibility
        public Dictionary<string,string>? Meta { get; set; }
        // Visual color of this part (if null, engine/color fallback used)
        public Microsoft.Maui.Graphics.Color? Color { get; set; }
        public bool Alive => HP > 0;

        // helper to get absolute rectangle for collision/drawing
        public RectF GetRect(float centerX, float centerY)
        {
            return new RectF(centerX + Offset.X - Width / 2, centerY + Offset.Y - Height / 2, Width, Height);
        }
    }
}
