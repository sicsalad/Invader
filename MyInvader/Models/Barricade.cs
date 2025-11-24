using Microsoft.Maui.Graphics;
using System.Numerics;

namespace MyInvader.Models
{
    public class Barricade
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; } = 80;
        public float Height { get; set; } = 40;
        // composed of small parts
        public List<Part> Parts { get; set; } = new List<Part>();

        public bool Alive => Parts != null && Parts.Count > 0;
    }
}
