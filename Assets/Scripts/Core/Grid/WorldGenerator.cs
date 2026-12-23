using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;

namespace PixelFactory.Core.Grid
{
    /// <summary>
    /// Deterministic seeded world generator creating a clear central starting zone,
    /// accessible Tier 1 resources (Aspen, Amethyst, Galena) right beside spawn,
    /// and concentric biome progression rings guaranteeing all 21 resource types on any map &gt;= 32x32.
    /// </summary>
    public static class WorldGenerator
    {
        private static readonly ResourceType[] WoodTiers = new ResourceType[]
        {
            ResourceType.Aspen,
            ResourceType.Cherry,
            ResourceType.Oak,
            ResourceType.Maple,
            ResourceType.Hickory,
            ResourceType.Purpleheart,
            ResourceType.Ebony
        };

        private static readonly ResourceType[] GemTiers = new ResourceType[]
        {
            ResourceType.Amethyst,
            ResourceType.Garnet,
            ResourceType.Aquamarine,
            ResourceType.Topaz,
            ResourceType.Chrysoberyl,
            ResourceType.Ruby,
            ResourceType.Diamond
        };

        private static readonly ResourceType[] OreTiers = new ResourceType[]
        {
            ResourceType.Galena,
            ResourceType.Gold,
            ResourceType.Chalcopyrite,
            ResourceType.Hematite,
            ResourceType.Ilmenite,
            ResourceType.Wolframite,
            ResourceType.Chromite
        };

        private static readonly ResourceType[][] CategoryTiers = new ResourceType[][]
        {
            WoodTiers,
            GemTiers,
            OreTiers
        };

        /// <summary>
        /// Generates a deterministic <see cref="TileGrid"/> of dimensions <paramref name="width"/> x <paramref name="height"/>
        /// for the given <paramref name="seed"/>.
        /// </summary>
        public static TileGrid Generate(int width, int height, int seed)
        {
            if (width <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Width must be positive.");
            }

            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "Height must be positive.");
            }

            TileGrid grid = new TileGrid(width, height, TerrainType.Grass);
            Random rng = new Random(seed);
            GridPos center = grid.Center;

            int minDim = Math.Min(width, height);
            int clearingRadius = ComputeClearingRadius(minDim);
            double baseAngle = rng.NextDouble() * Math.PI * 2.0;

            // 1. Paint biome terrain layers (central meadow, 3 organic biome wedges, deep slate outer rim)
            PaintTerrain(grid, center, clearingRadius, baseAngle, seed);

            // 2. Place guaranteed accessible Tier 1 starter clusters right outside the central clearing
            PlaceStarterClusters(grid, center, clearingRadius, baseAngle, rng);

            // 3. Place concentric progression rings for Tiers 2..7 across all 3 categories
            PlaceConcentricProgressionRings(grid, center, clearingRadius, baseAngle, rng);

            // 4. Add bonus exploration clusters on larger maps while keeping plenty of open build space
            if (minDim >= 36)
            {
                PlaceSecondaryClusters(grid, center, clearingRadius, baseAngle, rng);
            }

            // 5. Strict guarantee pass: ensure all 21 resource types exist on the map
            EnsureAll21ResourcesPresent(grid, center, clearingRadius, rng);

            // 6. Re-verify central spawn clearing is completely free of resources
            ClearSpawnPad(grid, center, clearingRadius);

            // 7. Final check: if ClearSpawnPad removed the last instance of any type on tiny maps, restore it outside clearing
            EnsureAll21ResourcesPresent(grid, center, clearingRadius, rng);

            return grid;
        }

        private static int ComputeClearingRadius(int minDim)
        {
            if (minDim >= 24)
            {
                return 3; // 7x7 open central build zone
            }

            if (minDim >= 14)
            {
                return 2; // 5x5 open central build zone
            }

            return 1;
        }

        private static void PaintTerrain(TileGrid grid, GridPos center, int clearingRadius, double baseAngle, int seed)
        {
            float halfW = grid.Width * 0.5f;
            float halfH = grid.Height * 0.5f;
            float maxRadius = Math.Max(4f, Math.Min(halfW, halfH) - 1f);

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridPos pos = new GridPos(x, y);
                    float dx = x - center.X;
                    float dy = y - center.Y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float radialFrac = dist / maxRadius;

                    float n1 = SmoothNoise(x * 0.14f, y * 0.14f, seed);
                    float n2 = SmoothNoise(x * 0.27f + 31.7f, y * 0.27f - 17.3f, seed ^ 0x5A17);

                    // Central spawn glade
                    if (dist <= clearingRadius + 1.25f + (n2 - 0.5f) * 1.2f)
                    {
                        grid.SetTerrain(pos, n1 > 0.45f ? TerrainType.Meadow : TerrainType.Grass);
                        continue;
                    }

                    // Deep outer rim for hardest materials
                    if (radialFrac + (n1 - 0.5f) * 0.18f >= 0.78f)
                    {
                        grid.SetTerrain(pos, TerrainType.DeepSlate);
                        continue;
                    }

                    // Angular biome sectors (Wood -> Grass/Meadow, Gem -> CrystalSoil, Ore -> Stone)
                    double angle = Math.Atan2(dy, dx) - baseAngle + (n1 - 0.5) * 0.65;
                    double normalized = NormalizeAngle(angle);
                    double sectorWidth = (Math.PI * 2.0) / 3.0;
                    int sector = (int)(normalized / sectorWidth) % 3;

                    switch (sector)
                    {
                        case 0: // Wood biome
                            grid.SetTerrain(pos, n2 > 0.58f ? TerrainType.Meadow : TerrainType.Grass);
                            break;
                        case 1: // Gem biome
                            grid.SetTerrain(pos, radialFrac < 0.35f && n2 > 0.65f ? TerrainType.Meadow : TerrainType.CrystalSoil);
                            break;
                        default: // Ore biome
                            grid.SetTerrain(pos, radialFrac < 0.35f && n2 > 0.70f ? TerrainType.Grass : TerrainType.Stone);
                            break;
                    }
                }
            }
        }

        private static void PlaceStarterClusters(TileGrid grid, GridPos center, int clearingRadius, double baseAngle, Random rng)
        {
            double sectorWidth = (Math.PI * 2.0) / 3.0;
            float starterRadius = clearingRadius + 2.4f;
            int minDim = Math.Min(grid.Width, grid.Height);
            int targetClusterSize = minDim >= 32 ? 6 : 4;

            // Place Aspen (Wood T1), Amethyst (Gem T1), Galena (Ore T1) right beside the clearing
            for (int catIndex = 0; catIndex < 3; catIndex++)
            {
                ResourceType starterType = CategoryTiers[catIndex][0];
                double sectorCenterAngle = baseAngle + (catIndex + 0.5) * sectorWidth;
                double jitter = (rng.NextDouble() - 0.5) * 0.28;
                double angle = sectorCenterAngle + jitter;

                int cx = center.X + (int)Math.Round(Math.Cos(angle) * starterRadius);
                int cy = center.Y + (int)Math.Round(Math.Sin(angle) * starterRadius);
                GridPos anchor = ClampInsideBorder(grid, new GridPos(cx, cy), 1);

                PlaceCluster(grid, anchor, starterType, targetClusterSize, center, clearingRadius, rng, allowOverwrite: false);
            }
        }

        private static void PlaceConcentricProgressionRings(TileGrid grid, GridPos center, int clearingRadius, double baseAngle, Random rng)
        {
            int minDim = Math.Min(grid.Width, grid.Height);
            float innerRadius = clearingRadius + 2.4f;
            float outerRadius = Math.Max(innerRadius + 3.0f, (minDim * 0.5f) - 2.0f);
            double sectorWidth = (Math.PI * 2.0) / 3.0;

            // Tiers 2..7 correspond to tierIndex 1..6
            for (int tierIndex = 1; tierIndex < 7; tierIndex++)
            {
                float t = tierIndex / 6.0f;
                float ringRadius = innerRadius + (outerRadius - innerRadius) * t;

                // Slightly smaller cluster size on compact maps so all rings stay clean and navigable
                int clusterSize = minDim >= 44
                    ? (tierIndex <= 3 ? 6 : 5)
                    : (tierIndex <= 3 ? 4 : 3);

                // Spiral offset prevents consecutive tiers from colliding on the exact same ray
                double spiralOffset = tierIndex * 0.38;

                for (int catIndex = 0; catIndex < 3; catIndex++)
                {
                    ResourceType resourceType = CategoryTiers[catIndex][tierIndex];
                    double sectorAngle = baseAngle + (catIndex + 0.5) * sectorWidth + spiralOffset;
                    double jitter = (rng.NextDouble() - 0.5) * 0.25;
                    double angle = sectorAngle + jitter;

                    int cx = center.X + (int)Math.Round(Math.Cos(angle) * ringRadius);
                    int cy = center.Y + (int)Math.Round(Math.Sin(angle) * ringRadius);
                    GridPos anchor = ClampInsideBorder(grid, new GridPos(cx, cy), 1);

                    int placed = PlaceCluster(grid, anchor, resourceType, clusterSize, center, clearingRadius, rng, allowOverwrite: false);

                    // If the chosen anchor was crowded, try shifted angles along the same concentric ring
                    if (placed == 0)
                    {
                        for (int attempt = 1; attempt <= 12 && placed == 0; attempt++)
                        {
                            double altAngle = angle + (attempt % 2 == 0 ? 1 : -1) * (attempt * 0.22);
                            int ax = center.X + (int)Math.Round(Math.Cos(altAngle) * ringRadius);
                            int ay = center.Y + (int)Math.Round(Math.Sin(altAngle) * ringRadius);
                            GridPos altAnchor = ClampInsideBorder(grid, new GridPos(ax, ay), 1);
                            placed = PlaceCluster(grid, altAnchor, resourceType, clusterSize, center, clearingRadius, rng, allowOverwrite: false);
                        }
                    }
                }
            }
        }

        private static void PlaceSecondaryClusters(TileGrid grid, GridPos center, int clearingRadius, double baseAngle, Random rng)
        {
            int minDim = Math.Min(grid.Width, grid.Height);
            float innerRadius = clearingRadius + 3.5f;
            float outerRadius = Math.Max(innerRadius + 4.0f, (minDim * 0.5f) - 2.0f);
            double sectorWidth = (Math.PI * 2.0) / 3.0;

            // Add a secondary deposit for each tier/category offset opposite the primary cluster
            // Scales gently with map size so ~80%+ of tiles remain open for factory construction
            int maxSecondaryTiers = minDim >= 48 ? 7 : 4;
            for (int tierIndex = 0; tierIndex < maxSecondaryTiers; tierIndex++)
            {
                float t = (tierIndex + 0.35f) / 6.35f;
                if (t > 1f) t = 1f;
                float ringRadius = innerRadius + (outerRadius - innerRadius) * t;
                int clusterSize = tierIndex <= 2 ? 4 : 3;

                for (int catIndex = 0; catIndex < 3; catIndex++)
                {
                    ResourceType resourceType = CategoryTiers[catIndex][tierIndex];
                    // Place on the opposite side of its biome wedge or corner
                    double angle = baseAngle + (catIndex + 0.15) * sectorWidth + Math.PI + (tierIndex * 0.45) + (rng.NextDouble() - 0.5) * 0.3;

                    // Allow secondary deposits to take advantage of rectangular corners as well
                    float maxX = (grid.Width * 0.5f) - 2.5f;
                    float maxY = (grid.Height * 0.5f) - 2.5f;
                    float radiusX = Math.Min(maxX, ringRadius * (grid.Width / (float)minDim));
                    float radiusY = Math.Min(maxY, ringRadius * (grid.Height / (float)minDim));

                    int cx = center.X + (int)Math.Round(Math.Cos(angle) * radiusX);
                    int cy = center.Y + (int)Math.Round(Math.Sin(angle) * radiusY);
                    GridPos anchor = ClampInsideBorder(grid, new GridPos(cx, cy), 1);

                    // Skip if another resource is already directly at the anchor to keep deposits cleanly separated
                    if (!grid.HasResource(anchor) && !IsInsideClearing(anchor, center, clearingRadius + 1))
                    {
                        PlaceCluster(grid, anchor, resourceType, clusterSize, center, clearingRadius, rng, allowOverwrite: false);
                    }
                }
            }
        }

        private static void EnsureAll21ResourcesPresent(TileGrid grid, GridPos center, int clearingRadius, Random rng)
        {
            int minDim = Math.Min(grid.Width, grid.Height);
            float innerRadius = clearingRadius + 2.0f;
            float outerRadius = Math.Max(innerRadius + 2.0f, (minDim * 0.5f) - 1.5f);

            for (int catIndex = 0; catIndex < 3; catIndex++)
            {
                for (int tierIndex = 0; tierIndex < 7; tierIndex++)
                {
                    ResourceType type = CategoryTiers[catIndex][tierIndex];
                    if (grid.CountResourcesOfType(type) > 0)
                    {
                        continue;
                    }

                    float targetRadius = innerRadius + (outerRadius - innerRadius) * (tierIndex / 6.0f);
                    GridPos bestSpot;
                    if (TryFindFreeSpotNearRadius(grid, center, clearingRadius, targetRadius, out bestSpot))
                    {
                        int placed = PlaceCluster(grid, bestSpot, type, 3, center, clearingRadius, rng, allowOverwrite: false);
                        if (placed == 0)
                        {
                            PlaceSingleNode(grid, bestSpot, type, tierIndex);
                        }
                    }
                }
            }
        }

        private static bool TryFindFreeSpotNearRadius(TileGrid grid, GridPos center, int clearingRadius, float targetRadius, out GridPos result)
        {
            bool found = false;
            float bestScore = float.MaxValue;
            result = GridPos.Zero;

            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridPos pos = new GridPos(x, y);
                    if (grid.HasResource(pos) || IsInsideClearing(pos, center, clearingRadius))
                    {
                        continue;
                    }

                    float dx = x - center.X;
                    float dy = y - center.Y;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float score = Math.Abs(dist - targetRadius);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        result = pos;
                        found = true;
                    }
                }
            }

            if (found)
            {
                return true;
            }

            // Fallback for extremely tiny maps where everything outside the clearing is occupied
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    GridPos pos = new GridPos(x, y);
                    if (!grid.HasResource(pos))
                    {
                        result = pos;
                        return true;
                    }
                }
            }

            return false;
        }

        private static int PlaceCluster(
            TileGrid grid,
            GridPos anchor,
            ResourceType resourceType,
            int targetCount,
            GridPos center,
            int clearingRadius,
            Random rng,
            bool allowOverwrite)
        {
            int tierIndex = GetTierIndex(resourceType);
            List<GridPos> frontier = new List<GridPos>();
            HashSet<GridPos> visited = new HashSet<GridPos>();
            frontier.Add(anchor);
            visited.Add(anchor);

            int placed = 0;
            int safetyIterations = targetCount * 10 + 16;

            while (frontier.Count > 0 && placed < targetCount && safetyIterations-- > 0)
            {
                // Pick semi-randomly from frontier for organic blobby clusters
                int idx = placed == 0 ? 0 : rng.Next(frontier.Count);
                GridPos current = frontier[idx];
                frontier.RemoveAt(idx);

                if (!grid.InBounds(current) || IsInsideClearing(current, center, clearingRadius))
                {
                    continue;
                }

                if (!allowOverwrite && grid.HasResource(current))
                {
                    continue;
                }

                PlaceSingleNode(grid, current, resourceType, tierIndex);
                placed++;

                GridPos[] neighbors = current.Neighbors4();
                for (int i = 0; i < neighbors.Length; i++)
                {
                    GridPos next = neighbors[i];
                    if (grid.InBounds(next) && !visited.Contains(next) && !IsInsideClearing(next, center, clearingRadius))
                    {
                        visited.Add(next);
                        frontier.Add(next);
                    }
                }
            }

            return placed;
        }

        private static void PlaceSingleNode(TileGrid grid, GridPos pos, ResourceType resourceType, int tierIndex)
        {
            grid.SetResource(pos, new ResourceNode(pos, resourceType));

            // Harmonize underlying tile terrain with the resource category & hardness tier
            TerrainType matchingTerrain = GetPreferredTerrain(resourceType, tierIndex);
            grid.SetTerrain(pos, matchingTerrain);
        }

        private static TerrainType GetPreferredTerrain(ResourceType type, int tierIndex)
        {
            if (tierIndex >= 5)
            {
                return TerrainType.DeepSlate;
            }

            int val = (int)type;
            if (val < 10)
            {
                return tierIndex <= 1 ? TerrainType.Meadow : TerrainType.Grass;
            }

            if (val < 20)
            {
                return TerrainType.CrystalSoil;
            }

            return TerrainType.Stone;
        }

        private static int GetTierIndex(ResourceType type)
        {
            int val = (int)type;
            if (val < 10) return val;
            if (val < 20) return val - 10;
            return val - 20;
        }

        private static void ClearSpawnPad(TileGrid grid, GridPos center, int clearingRadius)
        {
            for (int dy = -clearingRadius; dy <= clearingRadius; dy++)
            {
                for (int dx = -clearingRadius; dx <= clearingRadius; dx++)
                {
                    GridPos pos = new GridPos(center.X + dx, center.Y + dy);
                    if (grid.InBounds(pos))
                    {
                        grid.RemoveResource(pos);
                    }
                }
            }
        }

        private static bool IsInsideClearing(GridPos pos, GridPos center, int clearingRadius)
        {
            return Math.Abs(pos.X - center.X) <= clearingRadius &&
                   Math.Abs(pos.Y - center.Y) <= clearingRadius;
        }

        private static GridPos ClampInsideBorder(TileGrid grid, GridPos pos, int margin)
        {
            int minX = Math.Min(margin, grid.Width - 1);
            int maxX = Math.Max(minX, grid.Width - 1 - margin);
            int minY = Math.Min(margin, grid.Height - 1);
            int maxY = Math.Max(minY, grid.Height - 1 - margin);

            int x = pos.X < minX ? minX : (pos.X > maxX ? maxX : pos.X);
            int y = pos.Y < minY ? minY : (pos.Y > maxY ? maxY : pos.Y);
            return new GridPos(x, y);
        }

        private static double NormalizeAngle(double angle)
        {
            const double twoPi = Math.PI * 2.0;
            double result = angle % twoPi;
            if (result < 0.0)
            {
                result += twoPi;
            }
            return result;
        }

        private static float SmoothNoise(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x);
            int yi = (int)Math.Floor(y);
            float xf = x - xi;
            float yf = y - yi;

            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);

            float n00 = Hash01(xi, yi, seed);
            float n10 = Hash01(xi + 1, yi, seed);
            float n01 = Hash01(xi, yi + 1, seed);
            float n11 = Hash01(xi + 1, yi + 1, seed);

            float nx0 = n00 + (n10 - n00) * u;
            float nx1 = n01 + (n11 - n01) * u;
            return nx0 + (nx1 - nx0) * v;
        }

        private static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= (h >> 16);
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }
    }
}
