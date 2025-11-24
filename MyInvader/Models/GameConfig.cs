using System.Collections.Generic;
using System.Text.Json.Serialization;
using MyInvader.Models;

namespace MyInvader.Models
{
    public class GameConfig
    {
        public FieldConfig Field { get; set; } = new FieldConfig();
        public UnitConfig Unit { get; set; } = new UnitConfig();
        public ScaleConfig Scale { get; set; } = new ScaleConfig();
        public ControlConfig Control { get; set; } = new ControlConfig();
        public int EnemySpeedBase { get; set; } = 20;
        public ModelCollections Models { get; set; } = new ModelCollections();
        // Mapping from model cell value (as string) to piece definition (hp + color)
        [JsonPropertyName("modelPieces")]
        public Dictionary<string, ModelPieceDef> ModelPieces { get; set; } = new Dictionary<string, ModelPieceDef>();

        // New preferred name: cellMap (supports backward compatibility with modelPieces)
        [JsonPropertyName("cellMap")]
        public Dictionary<string, ModelPieceDef> CellMap { get; set; } = new Dictionary<string, ModelPieceDef>();
        public List<LevelDef> Levels { get; set; } = new List<LevelDef>();
        // UI layout definition: ordered list of sections with percent height (sums should be 100)
        public List<UILayoutSection> UILayout { get; set; } = new List<UILayoutSection>()
        {
            new UILayoutSection { Name = "ad", Percent = 15 },
            new UILayoutSection { Name = "header", Percent = 10 },
            new UILayoutSection { Name = "game", Percent = 65 },
            new UILayoutSection { Name = "controls", Percent = 10 },
        };
    }

    public class FieldConfig { public int Width { get; set; } = 360; public int Height { get; set; } = 640; public bool MobileOptimized { get; set; } = true; }
    public class UnitConfig { public int CellSize { get; set; } = 4; public int CellSpacing { get; set; } = 1; }

    public class ScaleConfig
    {
        // If true, attempt to counter the system DPI scale so the app appears as if running at 100% scaling.
        public bool Force100Percent { get; set; } = false;
        // Optional manual factor to multiply the final render scale by (default 1.0)
        public double ManualFactor { get; set; } = 1.0;
        // Optional target device PPI to emulate (e.g. a phone's physical pixel density).
        // Used on Windows to compute a desktop DIP size that matches the target device's physical size.
        public double TargetDevicePpi { get; set; } = 395.0;
    }

    public class ModelCollections
    {
        public Dictionary<string, List<List<int>>> Enemies { get; set; } = new Dictionary<string, List<List<int>>>();
        public Dictionary<string, List<List<int>>> Barricades { get; set; } = new Dictionary<string, List<List<int>>>();
        public Dictionary<string, List<List<int>>> Player { get; set; } = new Dictionary<string, List<List<int>>>();
    }

    public class LevelDef
    {
        // Ordered list of barricade model names. Each entry becomes one barricade
        // placed left->right in the given order. Models may repeat.
        public List<string> BarricadeModels { get; set; } = new List<string>() { "blockSmall", "blockSmall", "blockSmall", "blockSmall" };
        // Now a list of rows; each row is a list of model names for that row.
        // The number of inner lists determines how many enemy rows this level has.
        public List<List<string>> EnemyModelsRow { get; set; } = new List<List<string>>();
        // Spacing between enemy rows in pixels
        public int EnemyRowSpacing { get; set; } = 10;
        // Top offset for the first enemy row in pixels
        public int EnemyTopOffset { get; set; } = 40;
        // Per-level cell size and spacing
        public int CellSize { get; set; } = 4;
        public int CellSpacing { get; set; } = 1;
    }

    public class ModelPieceDef
    {
        public int HP { get; set; } = 1;
        // color as hex (#RRGGBB or #AARRGGBB) or named (e.g. "Green")
        public string Color { get; set; } = "Green";
    }

    public class UILayoutSection
    {
        // section name: one of "ad", "header", "game", "controls" (case-insensitive)
        public string Name { get; set; } = "game";
        // percentage height of the whole page (0..100)
        public int Percent { get; set; } = 0;
    }
}
