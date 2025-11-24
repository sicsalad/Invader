using System.Numerics;

namespace MyInvader.Models
{
    public enum BulletOwner { Player, Enemy }

    public class Bullet
    {
        public Vector2 Position { get; set; }
        public Vector2 Velocity { get; set; }
        public float Radius { get; set; } = 4;
        public BulletOwner Owner { get; set; }
    }
}
