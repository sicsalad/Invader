using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using System.Numerics;
using MyInvader.Models;

namespace MyInvader
{
        public class GameEngine
        {
        // Játék szüneteltetése
        public bool Paused { get; private set; } = false;
        public void SetPaused(bool value)
        {
            Paused = value;
        }

        // Helper for UI: get current player HP
        public int GetPlayerHP() => PlayerPartsHP;
            // Helper for UI: get current lives
            public int GetPlayerLives() => Lives;
        public GameDrawable Drawable { get; }

        // logical state
        public float Width { get; private set; } = 480;
        public float Height { get; private set; } = 800;

        // player
        Vector2 playerPos;
        float playerWidth = 60;
        float playerHeight = 16;
        int playerDirection = 0; // -1 left, 1 right, 0 none
        float playerSpeed = 240; // px/sec when holding
        bool autoFire = false;
        float autoFireCooldown = 0.22f;
        float autoFireTimer = 0f;
        public int Score { get; private set; } = 0;
        // player parts
        List<Part> playerParts = new List<Part>();
        // particle effects
        class Particle { public Vector2 Pos = new Vector2(); public Vector2 Vel = new Vector2(); public float Life = 0f; public Color Color = Colors.White; public float Size = 1f; }
        List<Particle> particles = new List<Particle>();

        // level-up animation
        bool showLevelUp = false;
        float levelUpTimer = 0f;
        int nextLevelIndex = 0;

        // enemies & bullets
        List<Enemy> enemies = new List<Enemy>();
        List<Bullet> bullets = new List<Bullet>();
        List<Barricade> barricades = new List<Barricade>();

        int levelIndex = 0;
        int lives = 3;

        float enemyDir = 1; // 1:right, -1:left
        float enemySpeedBase = 20;
        // configuration-driven values
        MyInvader.Models.GameConfig? config = null;
        int unitCellSize = 4;
        int unitCellSpacing = 1;
        // modelPieces: maps model cell value -> (HP, Color)
        Dictionary<int, (int HP, Color Color)> modelPieces = new Dictionary<int, (int, Color)>();
        // render scaling: multiplier applied to the drawn content after fitting to view
        public float RenderScale { get; set; } = 1f;
        // if true, caller/platform attempted to force 100% appearance by applying inverse system scale
        public bool ForceSystemScaleTo100 { get; set; } = false;
        // manual factor provided from config
        public double ManualRenderFactor { get; set; } = 1.0;
        // show debugging overlay (sizes/scales) when true
        public bool ShowDebugOverlay { get; set; } = false;

        Random rnd = new Random();

        // Expose useful read-only properties for UI
        public int Lives => lives;
        public int PlayerPartsHP
        {
            get
            {
                int sum = 0;
                foreach (var p in playerParts) sum += p.HP;
                return sum;
            }
        }

        public GameEngine()
        {
            Drawable = new GameDrawable(this);
            SetupLevel(0);
        }

        // Apply configuration loaded from JSON
        public void ApplyConfig(MyInvader.Models.GameConfig cfg)
        {
            if (cfg == null) return;
            config = cfg;
            unitCellSize = cfg.Unit?.CellSize ?? unitCellSize;
            unitCellSpacing = cfg.Unit?.CellSpacing ?? unitCellSpacing;
            enemySpeedBase = cfg.EnemySpeedBase > 0 ? cfg.EnemySpeedBase : enemySpeedBase;
            modelPieces.Clear();
            // support new `CellMap` key with fallback to older `ModelPieces` for backward compatibility
            var sourceMap = cfg.CellMap != null && cfg.CellMap.Count > 0 ? cfg.CellMap : cfg.ModelPieces;
            if (sourceMap != null)
            {
                foreach (var kv in sourceMap)
                {
                    if (int.TryParse(kv.Key, out int k))
                    {
                        var piece = kv.Value;
                        var col = ParseColor(piece.Color);
                        modelPieces[k] = (piece.HP, col);
                    }
                }
            }
            // scale config: apply manual factor and record whether we should force 100% appearance
            if (cfg.Scale != null)
            {
                ManualRenderFactor = cfg.Scale.ManualFactor > 0 ? cfg.Scale.ManualFactor : 1.0;
                ForceSystemScaleTo100 = cfg.Scale.Force100Percent;
            }
            // enable debug overlay from config if present
            try { ShowDebugOverlay = cfg.Field?.MobileOptimized == true ? true : ShowDebugOverlay; } catch { }
            // reinitialize level to apply new models/spacing
            try { SetupLevel(levelIndex); } catch { }
        }

        Color ParseColor(string? s)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(s)) return Colors.Green;
                s = s.Trim();
                if (s.StartsWith("#"))
                {
                    var hex = s.Substring(1);
                    if (hex.Length == 6)
                    {
                        var r = Convert.ToInt32(hex.Substring(0, 2), 16);
                        var g = Convert.ToInt32(hex.Substring(2, 2), 16);
                        var b = Convert.ToInt32(hex.Substring(4, 2), 16);
                        return Color.FromRgb(r / 255f, g / 255f, b / 255f);
                    }
                    if (hex.Length == 8)
                    {
                        var a = Convert.ToInt32(hex.Substring(0, 2), 16);
                        var r = Convert.ToInt32(hex.Substring(2, 2), 16);
                        var g = Convert.ToInt32(hex.Substring(4, 2), 16);
                        var b = Convert.ToInt32(hex.Substring(6, 2), 16);
                        return Color.FromRgba(r / 255f, g / 255f, b / 255f, a / 255f);
                    }
                }
                // try named Colors property
                var prop = typeof(Colors).GetProperty(s, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase);
                if (prop != null)
                {
                    var val = prop.GetValue(null);
                    if (val is Color cc) return cc;
                }
            }
            catch { }
            return Colors.Green;
        }

        void SetupLevel(int index)
        {
            levelIndex = Math.Clamp(index, 0, 4);
            enemies.Clear();
            bullets.Clear();
            barricades.Clear();

            // player center bottom
            playerPos = new Vector2(Width / 2, Height - 60);

            // create enemies using configuration models if available
            List<List<string>>? modelRows = null;
            int enemyRowSpacing = 40;
            int enemyTopOffset = 60;
            if (config != null && config.Levels != null && config.Levels.Count > levelIndex)
            {
                var level = config.Levels[levelIndex];
                modelRows = level.EnemyModelsRow;
                enemyRowSpacing = level.EnemyRowSpacing;
                enemyTopOffset = level.EnemyTopOffset;
                // override global cell size/spacing if present in level
                unitCellSize = level.CellSize;
                unitCellSpacing = level.CellSpacing;
            }

            int rows = (modelRows != null && modelRows.Count > 0) ? modelRows.Count : 3 + levelIndex;
            for (int r = 0; r < rows; r++)
            {
                var rowModels = (modelRows != null && r < modelRows.Count) ? modelRows[r] : null;
                int cols = (rowModels != null && rowModels.Count > 0) ? rowModels.Count : 8;

                // compute horizontal spacing based on model widths
                float maxModelWidth = 40f;
                if (rowModels != null)
                {
                    foreach (var mn in rowModels)
                    {
                        maxModelWidth = MathF.Max(maxModelWidth, GetModelWidth(mn));
                    }
                }
                float spacingX = MathF.Max(maxModelWidth + 8f, 40f);

                // ensure columns fit within available width; reduce cols if needed
                float available = Width - 40f; // leave margin
                if (spacingX * cols > available)
                {
                    cols = Math.Max(1, (int)Math.Floor((available + (spacingX - maxModelWidth)) / spacingX));
                }

                for (int c = 0; c < cols; c++)
                {
                    var e = new Enemy();
                    e.Position = new Vector2(60 + c * spacingX, enemyTopOffset + r * enemyRowSpacing);
                    e.Speed = enemySpeedBase + levelIndex * 8;
                    // choose model name
                    string modelName = (rowModels != null && rowModels.Count > 0) ? rowModels[c % rowModels.Count] : null;
                    // build parts for this ship, top rows stronger
                    int baseHP = 1 + (rows - r - 1) / Math.Max(1, rows / 3); // top rows slightly stronger
                    baseHP += levelIndex / 2; // increase with level
                    if (!string.IsNullOrEmpty(modelName) && config != null)
                    {
                        e.ModelName = modelName;
                        e.Parts = BuildPartsFromModel(modelName, "enemies", baseHP);
                        e.InitialHP = 0;
                        foreach (var p in e.Parts) e.InitialHP += p.HP;
                    }
                    else
                    {
                        // fallback to older shape-based parts
                        int t = c % 3;
                        if (t == 0) e.Shape = EnemyShape.ShipA;
                        else if (t == 1) e.Shape = EnemyShape.ShipB;
                        else e.Shape = EnemyShape.ShipC;
                        e.Parts = BuildShipParts(e.Shape, baseHP);
                        e.InitialHP = e.Parts.Count * baseHP;
                    }
                    // compute width/height from parts extents so movement bounds are correct
                    if (e.Parts != null && e.Parts.Count > 0)
                    {
                        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                        foreach (var p in e.Parts)
                        {
                            minX = MathF.Min(minX, p.Offset.X - p.Width / 2);
                            maxX = MathF.Max(maxX, p.Offset.X + p.Width / 2);
                            minY = MathF.Min(minY, p.Offset.Y - p.Height / 2);
                            maxY = MathF.Max(maxY, p.Offset.Y + p.Height / 2);
                        }
                        e.Width = maxX - minX;
                        e.Height = maxY - minY;
                    }
                    enemies.Add(e);
                }
            }

            // create barricades per-level using ordered model list if provided
            List<string>? barricadeModels = null;
            if (config != null && config.Levels != null && config.Levels.Count > levelIndex)
            {
                barricadeModels = config.Levels[levelIndex].BarricadeModels;
            }

            int barricadeCount = (barricadeModels != null && barricadeModels.Count > 0) ? barricadeModels.Count : 4;
            for (int i = 0; i < barricadeCount; i++)
            {
                var b = new Barricade();
                float gap = Width / (barricadeCount + 1);
                float centerX = gap * (i + 1);
                float centerY = Height - 160;
                b.X = centerX; b.Y = centerY;

                if (barricadeModels != null && i < barricadeModels.Count && config != null)
                {
                    var modelName = barricadeModels[i];
                    b.Parts = BuildPartsFromModel(modelName, "barricades", 1);
                }
                else
                {
                    // fallback to older fixed barricade layout
                    b.Parts = BuildBarricadeParts(centerX, centerY, 5, 3, 14, 12); // cols, rows, partW, partH
                }

                barricades.Add(b);
            }

            // build player parts
            playerParts = BuildPlayerParts();
        }

        public void MovePlayer(int dir)
        {
            // legacy discrete move (still available)
            playerPos.X += dir * 20;
            playerPos.X = (float)Math.Clamp(playerPos.X, playerWidth / 2, Width - playerWidth / 2);
        }

        public void PlayerFire()
        {
            bullets.Add(new Bullet
            {
                Position = new Vector2(playerPos.X, playerPos.Y - 10),
                Velocity = new Vector2(0, -300),
                Owner = BulletOwner.Player
            });
        }

        public void SetPlayerDirection(int dir, float speed = 1f)
        {
            playerDirection = dir;
            playerSpeed = 240 * speed;
        }

        public void StartAutoFire()
        {
            autoFire = true; autoFireTimer = 0f;
        }

        public void StopAutoFire()
        {
            autoFire = false;
        }

        public void Update(float dt)
        {
            if (showLevelUp) // during level-up freeze updates except timer
            {
                // allow level-up timer to run in Update flow
            }

            if (Paused)
                return;

            // ensure size from drawable
            Width = Drawable.Width > 0 ? Drawable.Width : Width;
            Height = Drawable.Height > 0 ? Drawable.Height : Height;

            // player continuous movement
            if (playerDirection != 0)
            {
                playerPos.X += playerDirection * playerSpeed * dt;
                playerPos.X = (float)Math.Clamp(playerPos.X, playerWidth / 2, Width - playerWidth / 2);
            }

            // auto-fire handling
            if (autoFire)
            {
                autoFireTimer -= dt;
                if (autoFireTimer <= 0f)
                {
                    PlayerFire();
                    autoFireTimer = autoFireCooldown;
                }
            }

            // move enemies horizontally
            float leftMost = float.MaxValue, rightMost = float.MinValue;
            foreach (var e in enemies)
            {
                leftMost = MathF.Min(leftMost, e.Position.X - e.Width / 2);
                rightMost = MathF.Max(rightMost, e.Position.X + e.Width / 2);
            }

            if (leftMost < 10 && enemyDir < 0) { enemyDir = 1; foreach (var e in enemies) e.Position = e.Position + new Vector2(0, 10); }
            if (rightMost > Width - 10 && enemyDir > 0) { enemyDir = -1; foreach (var e in enemies) e.Position = e.Position + new Vector2(0, 10); }

            foreach (var e in enemies)
            {
                e.Position = e.Position + new Vector2(enemyDir * e.Speed * dt, 0);
                // enemy random fire
                if (rnd.NextDouble() < 0.006 + levelIndex * 0.002)
                {
                    // fire from a random alive part if any
                    var parts = e.Parts;
                    if (parts != null && parts.Count > 0)
                    {
                        var p = parts[rnd.Next(parts.Count)];
                        var pos = new Vector2(e.Position.X + p.Offset.X, e.Position.Y + p.Offset.Y + p.Height / 2 + 4);
                        bullets.Add(new Bullet { Position = pos, Velocity = new Vector2(0, 140 + levelIndex * 30), Owner = BulletOwner.Enemy });
                    }
                }
            }

            // move bullets
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                b.Position = b.Position + b.Velocity * dt;
                if (b.Position.Y < -50 || b.Position.Y > Height + 50) bullets.RemoveAt(i);
            }

            // collisions: player bullets vs enemies AND enemy bullets vs player/barricades
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                if (b.Owner == BulletOwner.Player)
                {
                    bool removed = false;
                    // check enemy parts
                    for (int j = enemies.Count - 1; j >= 0 && !removed; j--)
                    {
                        var e = enemies[j];
                        if (e.Parts == null) continue;
                        for (int pi = e.Parts.Count - 1; pi >= 0; pi--)
                        {
                            var part = e.Parts[pi];
                            var rect = part.GetRect(e.Position.X, e.Position.Y);
                            if (rect.Contains(new PointF(b.Position.X, b.Position.Y)))
                            {
                                // damage part
                                part.HP -= 1;
                                bullets.RemoveAt(i);
                                removed = true;
                                // if part destroyed, spawn particles and remove
                                if (part.HP <= 0)
                                {
                                    SpawnPartExplosion(e.Position + part.Offset, 10);
                                    e.Parts.RemoveAt(pi);
                                }
                                // if enemy has no parts, award points and remove
                                if (e.Parts.Count == 0)
                                {
                                    Score += e.InitialHP * 10;
                                    enemies.RemoveAt(j);
                                }
                                break;
                            }
                        }
                    }
                    if (removed) continue;

                    // player bullet vs barricade parts
                    for (int bi = barricades.Count - 1; bi >= 0 && !removed; bi--)
                    {
                        var bar = barricades[bi];
                        if (bar.Parts == null) continue;
                        for (int pi = bar.Parts.Count - 1; pi >= 0; pi--)
                        {
                            var part = bar.Parts[pi];
                            var rect = part.GetRect(bar.X, bar.Y);
                            if (rect.Contains(new PointF(b.Position.X, b.Position.Y)))
                            {
                                bar.Parts.RemoveAt(pi);
                                bullets.RemoveAt(i);
                                removed = true;
                                break;
                            }
                        }
                    }
                }
                else // enemy bullet
                {
                    bool removed = false;
                    // check player parts
                    for (int pi = playerParts.Count - 1; pi >= 0; pi--)
                    {
                        var part = playerParts[pi];
                        var rect = part.GetRect(playerPos.X, playerPos.Y);
                        if (rect.Contains(new PointF(b.Position.X, b.Position.Y)))
                        {
                            part.HP -= 1;
                            bullets.RemoveAt(i);
                            removed = true;
                            if (part.HP <= 0)
                            {
                                SpawnPartExplosion(playerPos + part.Offset, 8);
                                playerParts.RemoveAt(pi);
                            }
                            if (playerParts.Count == 0)
                            {
                                // lose life and respawn player parts
                                lives -= 1;
                                if (lives <= 0)
                                {
                                    SetupLevel(0); lives = 3;
                                }
                                else
                                {
                                    playerParts = BuildPlayerParts();
                                }
                            }
                            break;
                        }
                    }
                    if (removed) continue;

                    // check barricade parts
                    for (int bi = 0; bi < barricades.Count && !removed; bi++)
                    {
                        var bar = barricades[bi];
                        if (bar.Parts == null) continue;
                        for (int pi = bar.Parts.Count - 1; pi >= 0; pi--)
                        {
                            var part = bar.Parts[pi];
                            // barricade parts offsets are relative to center position computed at creation time: we stored absolute positions in Offset for convenience
                            var rect = part.GetRect(bar.X, bar.Y);
                            if (rect.Contains(new PointF(b.Position.X, b.Position.Y)))
                            {
                                part.HP -= 1;
                                bullets.RemoveAt(i);
                                removed = true;
                                if (part.HP <= 0)
                                {
                                    SpawnPartExplosion(new Vector2(bar.X, bar.Y) + part.Offset, 6);
                                    bar.Parts.RemoveAt(pi);
                                }
                                break;
                            }
                        }
                    }
                }
            }

            // player bullets vs barricades (per-part)
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                if (b.Owner != BulletOwner.Player) continue;
                bool removed = false;
                for (int bi = 0; bi < barricades.Count && !removed; bi++)
                {
                    var bar = barricades[bi];
                    if (bar.Parts == null) continue;
                    for (int pi = bar.Parts.Count - 1; pi >= 0; pi--)
                    {
                        var part = bar.Parts[pi];
                        var rect = part.GetRect(bar.X, bar.Y);
                        if (rect.Contains(new PointF(b.Position.X, b.Position.Y)))
                        {
                            bar.Parts.RemoveAt(pi);
                            bullets.RemoveAt(i);
                            removed = true;
                            break;
                        }
                    }
                }
            }

            // level complete -> show level-up message then advance
            if (enemies.Count == 0 && !showLevelUp)
            {
                showLevelUp = true;
                levelUpTimer = 1.6f;
                nextLevelIndex = levelIndex < 4 ? levelIndex + 1 : 0;
            }

            if (showLevelUp)
            {
                levelUpTimer -= dt;
                if (levelUpTimer <= 0f)
                {
                    showLevelUp = false;
                    SetupLevel(nextLevelIndex);
                }
            }

            // update particles
            for (int pi = particles.Count - 1; pi >= 0; pi--)
            {
                var p = particles[pi];
                p.Pos += p.Vel * dt;
                p.Vel *= 0.98f;
                p.Life -= dt;
                if (p.Life <= 0) particles.RemoveAt(pi);
                else particles[pi] = p;
            }
        }

        // Allow external callers (UI) to change the logical field size at runtime
        public void SetLogicalFieldSize(int w, int h)
        {
            if (w > 0) Width = w;
            if (h > 0) Height = h;
            try { SetupLevel(levelIndex); } catch { }
        }


        // ----- helpers to build part-based entities -----
        List<Part> BuildShipParts(EnemyShape shape, int baseHP)
        {
            var parts = new List<Part>();
            // produce ships with part counts in the 6..10 range
            if (shape == EnemyShape.ShipA)
            {
                // smallest: 2 rows x 3 cols = 6 parts
                int rows = 2, cols = 3;
                float partW = 14, partH = 10;
                float totalW = cols * partW + (cols - 1) * 2;
                float startY = - (rows - 1) * (partH + 2) / 2;
                for (int r = 0; r < rows; r++)
                {
                    float rowY = startY + r * (partH + 2);
                    for (int c = 0; c < cols; c++)
                    {
                        float ox = -totalW / 2 + partW / 2 + c * (partW + 2);
                        int hp = baseHP + (r == 0 ? 1 : 0);
                        parts.Add(new Part { Offset = new Vector2(ox, rowY), Width = partW, Height = partH, HP = hp, Level = hp });
                    }
                }
            }
            else if (shape == EnemyShape.ShipB)
            {
                // medium: 2 rows x 4 cols = 8 parts
                int rows = 2, cols = 4;
                float partW = 14, partH = 10;
                float totalW = cols * partW + (cols - 1) * 2;
                float startY = - (rows - 1) * (partH + 2) / 2;
                for (int r = 0; r < rows; r++)
                {
                    float rowY = startY + r * (partH + 2);
                    for (int c = 0; c < cols; c++)
                    {
                        float ox = -totalW / 2 + partW / 2 + c * (partW + 2);
                        int hp = baseHP + (r == 0 ? 1 : 0);
                        parts.Add(new Part { Offset = new Vector2(ox, rowY), Width = partW, Height = partH, HP = hp, Level = hp });
                    }
                }
            }
            else // ShipC: largest 2 rows x 5 cols = 10 parts
            {
                int rows = 2, cols = 5;
                float partW = 14, partH = 10;
                float totalW = cols * partW + (cols - 1) * 2;
                float startY = - (rows - 1) * (partH + 2) / 2;
                for (int r = 0; r < rows; r++)
                {
                    float rowY = startY + r * (partH + 2);
                    for (int c = 0; c < cols; c++)
                    {
                        float ox = -totalW / 2 + partW / 2 + c * (partW + 2);
                        int hp = baseHP + (c == cols/2 ? 1 : 0); // center column slightly stronger
                        parts.Add(new Part { Offset = new Vector2(ox, rowY), Width = partW, Height = partH, HP = hp, Level = hp });
                    }
                }
            }
            return parts;
        }

        List<Part> BuildPartsFromModel(string modelName, string modelType, int baseHP)
        {
            var parts = new List<Part>();
            if (config == null) return parts;
            List<List<int>>? grid = null;
            if (modelType == "enemies")
            {
                config.Models.Enemies?.TryGetValue(modelName, out grid);
            }
            else if (modelType == "barricades")
            {
                config.Models.Barricades?.TryGetValue(modelName, out grid);
            }
            else if (modelType == "player")
            {
                config.Models.Player?.TryGetValue(modelName, out grid);
            }

            if (grid == null) return parts;

            int rows = grid.Count;
            int cols = rows > 0 ? grid[0].Count : 0;
            float cellW = unitCellSize;
            float cellH = unitCellSize;
            float spacing = unitCellSpacing;
            float totalW = cols * cellW + MathF.Max(0, cols - 1) * spacing;
            float totalH = rows * cellH + MathF.Max(0, rows - 1) * spacing;
            float startY = -totalH / 2 + cellH / 2;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int v = grid[r][c];
                    if (v == 0) continue;
                    float ox = -totalW / 2 + cellW / 2 + c * (cellW + spacing);
                    float oy = startY + r * (cellH + spacing);
                    int hp = baseHP;
                    Color pcol = Colors.Green;
                    if (modelPieces != null && modelPieces.TryGetValue(v, out var mapped))
                    {
                        hp = mapped.HP;
                        pcol = mapped.Color;
                    }
                    parts.Add(new Part { Offset = new Vector2(ox, oy), Width = cellW, Height = cellH, HP = hp, Level = v, Color = pcol });
                }
            }
            return parts;
        }

        float GetModelWidth(string modelName)
        {
            if (config == null) return 36f;
            if (config.Models.Enemies != null && config.Models.Enemies.TryGetValue(modelName, out var g))
            {
                int cols = g.Count > 0 ? g[0].Count : 0;
                return cols * unitCellSize + MathF.Max(0, cols - 1) * unitCellSpacing;
            }
            if (config.Models.Barricades != null && config.Models.Barricades.TryGetValue(modelName, out var gb))
            {
                int cols = gb.Count > 0 ? gb[0].Count : 0;
                return cols * unitCellSize + MathF.Max(0, cols - 1) * unitCellSpacing;
            }
            return 36f;
        }

        // helper to compute ship width from parts
        float GetShipWidth(EnemyShape shape, int baseHP)
        {
            var parts = BuildShipParts(shape, baseHP);
            if (parts == null || parts.Count == 0) return 36f;
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in parts)
            {
                minX = MathF.Min(minX, p.Offset.X - p.Width / 2);
                maxX = MathF.Max(maxX, p.Offset.X + p.Width / 2);
            }
            return MathF.Max(36f, maxX - minX);
        }

        List<Part> BuildBarricadeParts(float centerX, float centerY, int cols, int rows, float partW, float partH)
        {
            var parts = new List<Part>();
            float totalW = cols * partW;
            float totalH = rows * partH;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float ox = c * partW - totalW / 2 + partW / 2;
                    float oy = r * partH - totalH / 2 + partH / 2;
                    parts.Add(new Part { Offset = new Vector2(ox, oy), Width = partW - 2, Height = partH - 2, HP = 1, Level = 1 });
                }
            }
            return parts;
        }

        List<Part> BuildPlayerParts()
        {
            var parts = new List<Part>();
            // center nose
            parts.Add(new Part { Offset = new Vector2(0, -8), Width = 16, Height = 8, HP = 2, Level = 2 });
            parts.Add(new Part { Offset = new Vector2(-10, 6), Width = 10, Height = 8, HP = 1, Level = 1 });
            parts.Add(new Part { Offset = new Vector2(0, 6), Width = 18, Height = 8, HP = 2, Level = 2 });
            parts.Add(new Part { Offset = new Vector2(10, 6), Width = 10, Height = 8, HP = 1, Level = 1 });
            return parts;
        }

        // Allow runtime adjustment of player speed via keyboard +/-
        public void AdjustPlayerSpeed(float delta)
        {
            playerSpeed = (float)Math.Clamp(playerSpeed + delta, 60f, 1200f);
        }

        void SpawnPartExplosion(Vector2 center, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var vel = new Vector2((float)(rnd.NextDouble() * 2 - 1) * 80f, (float)(rnd.NextDouble() * 2 - 1) * 80f);
                var col = Colors.Orange;
                particles.Add(new Particle { Pos = center, Vel = vel, Life = 0.45f + (float)rnd.NextDouble() * 0.3f, Color = col, Size = 3 + (float)rnd.NextDouble() * 3f });
            }
        }

        public class GameDrawable : IDrawable
        {
            GameEngine engine;
            public float Width { get; set; } = 480;
            public float Height { get; set; } = 800;
            public GameDrawable(GameEngine engine) { this.engine = engine; }

            public void Draw(ICanvas canvas, RectF dirtyRect)
            {
                // update drawable size for engine
                Width = dirtyRect.Width; Height = dirtyRect.Height;
                engine.Drawable.Width = Width; engine.Drawable.Height = Height;

                canvas.SaveState();
                    // compute scaling to map logical engine.Width/Height into available dirtyRect
                    float finalScale = 1f;
                    if (engine.Width > 0 && engine.Height > 0)
                    {
                        var scaleX = dirtyRect.Width / engine.Width;
                        var scaleY = dirtyRect.Height / engine.Height;
                        var scaleToFit = MathF.Min(scaleX, scaleY);
                        finalScale = scaleToFit * engine.RenderScale * (float)engine.ManualRenderFactor;
                    }

                    // clear background in physical pixels
                    canvas.FillColor = Colors.Black;
                    canvas.FillRectangle(dirtyRect);

                    // center and scale drawing so logical (engine.Width x engine.Height) maps properly
                    if (MathF.Abs(finalScale - 1f) > 0.0001f)
                    {
                        // offset in logical units so content is centered after scaling
                        float offsetX = (dirtyRect.Width / finalScale - engine.Width) / 2f;
                        float offsetY = (dirtyRect.Height / finalScale - engine.Height) / 2f;
                        canvas.Scale(finalScale, finalScale);
                        canvas.Translate(offsetX, offsetY);
                    }

                // draw player parts
                foreach (var part in engine.playerParts)
                {
                    canvas.FillColor = Colors.LightGreen;
                    var r = part.GetRect(engine.playerPos.X, engine.playerPos.Y);
                    canvas.FillRectangle(r);
                    try
                    {
                        if (part.Level > 1)
                        {
                            var sz = MathF.Min(12, MathF.Min(r.Width, r.Height) / 2);
                            var bx = r.Left;
                            var by = r.Top;
                            canvas.FillColor = Colors.Black;
                            canvas.FillRectangle(bx, by, sz, sz);
                            canvas.FontColor = Colors.White;
                            canvas.FontSize = sz - 2;
                            canvas.DrawString(part.Level.ToString(), bx + 1, by, HorizontalAlignment.Left);
                        }
                    }
                    catch { }
                }

                // draw enemies parts
                foreach (var e in engine.enemies)
                {
                    if (!e.Alive) continue;
                    Color col = Colors.CornflowerBlue;
                    switch (e.Shape)
                    {
                        case MyInvader.Models.EnemyShape.ShipA: col = Colors.Orange; break;
                        case MyInvader.Models.EnemyShape.ShipB: col = Colors.CornflowerBlue; break;
                        case MyInvader.Models.EnemyShape.ShipC: col = Colors.IndianRed; break;
                    }
                    foreach (var part in e.Parts)
                    {
                        canvas.FillColor = col;
                        var r = part.GetRect(e.Position.X, e.Position.Y);
                        canvas.FillRectangle(r);
                        // draw level badge if level > 1
                        try
                        {
                            if (part.Level > 1)
                            {
                                var sz = MathF.Min(12, MathF.Min(r.Width, r.Height) / 2);
                                var bx = r.Left;
                                var by = r.Top;
                                canvas.FillColor = Colors.Black;
                                canvas.FillRectangle(bx, by, sz, sz);
                                canvas.FontColor = Colors.White;
                                canvas.FontSize = sz - 2;
                                canvas.DrawString(part.Level.ToString(), bx + 1, by, HorizontalAlignment.Left);
                            }
                        }
                        catch { }
                    }
                }

                // draw bullets
                foreach (var b in engine.bullets)
                {
                    canvas.FillColor = b.Owner == BulletOwner.Player ? Colors.Yellow : Colors.Pink;
                    canvas.FillCircle(b.Position.X, b.Position.Y, b.Radius);
                }

                // draw particles
                foreach (var p in engine.particles)
                {
                    var alpha = MathF.Max(0, p.Life / 0.8f);
                    var c = p.Color.WithAlpha(alpha);
                    canvas.FillColor = c;
                    // draw as small squares to keep pixel-art feel
                    canvas.FillRectangle(p.Pos.X - p.Size / 2, p.Pos.Y - p.Size / 2, p.Size, p.Size);
                }

                // draw barricade parts
                foreach (var bar in engine.barricades)
                {
                    if (!bar.Alive) continue;
                    foreach (var part in bar.Parts)
                    {
                        canvas.FillColor = Colors.SandyBrown;
                        var r = part.GetRect(bar.X, bar.Y);
                        canvas.FillRectangle(r);
                    }
                }

                // HUD
                canvas.FontColor = Colors.White;
                canvas.FontSize = 14;
                canvas.DrawString($"Level: {engine.levelIndex + 1}   Enemies: {engine.enemies.Count}   Lives: {engine.lives}   Score: {engine.Score}", 10, 10, HorizontalAlignment.Left);

                // Level-up animation text
                if (engine.showLevelUp)
                {
                    canvas.FontSize = 40;
                    canvas.FontColor = Colors.Yellow;
                    var msg = $"Level {engine.nextLevelIndex + 1}";
                    canvas.DrawString(msg, dirtyRect.Width / 2, dirtyRect.Height / 2 - 20, HorizontalAlignment.Center);
                }

                // Debug overlay: sizes and scales
                if (engine.ShowDebugOverlay)
                {
                    try
                    {
                        canvas.FontSize = 12;
                        canvas.FontColor = Colors.Lime;
                        float gw = dirtyRect.Width;
                        float gh = dirtyRect.Height;
                        var info = $"View: {gw:0.0}x{gh:0.0}  Engine: {engine.Width:0.0}x{engine.Height:0.0}  RenderScale: {engine.RenderScale:0.00}  ManualFactor: {engine.ManualRenderFactor:0.00}";
                        canvas.DrawString(info, 8, 28, HorizontalAlignment.Left);
                    }
                    catch { }
                }

                canvas.RestoreState();
            }
        }
    }
}
