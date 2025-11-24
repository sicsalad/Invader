namespace MyInvader.Models
{
    public class ControlConfig
    {
        // Középső "halott" zóna százaléka (pl. 0.20 = 20%)
        public double DeadZonePercent { get; set; } = 0.20;
        // Gyorsulási zóna százaléka (pl. 0.25 = 25%)
        public double AccelZonePercent { get; set; } = 0.25;
        // Szélső zóna százaléka (pl. 0.15 = 15%)
        public double EdgeZonePercent { get; set; } = 0.15;
    }
}
