using System;
using System.Collections.Generic;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;

namespace PixelFactory.Tests
{
    [TestClass]
    public class ResourceAndCatalogTests
    {
        [TestMethod]
        public void All7Trees_ExactOrder_StrictlyIncreasingHpAndRegen()
        {
            ResourceType[] expectedOrder = new ResourceType[]
            {
                ResourceType.Aspen,
                ResourceType.Cherry,
                ResourceType.Oak,
                ResourceType.Maple,
                ResourceType.Hickory,
                ResourceType.Purpleheart,
                ResourceType.Ebony
            };

            IReadOnlyList<ResourceDefinition> woods = ResourceCatalog.GetByCategory(ResourceCategory.Wood);
            Assert.AreEqual(7, woods.Count, "Expected exactly 7 tree types.");

            float prevHp = 0f;
            float prevRegen = 0f;

            for (int i = 0; i < expectedOrder.Length; i++)
            {
                ResourceDefinition def = woods[i];
                Assert.AreEqual(expectedOrder[i], def.Type, $"Wood index {i} mismatch.");
                Assert.AreEqual(ResourceCategory.Wood, def.Category);
                Assert.AreEqual(i + 1, def.HardnessTier, $"Expected HardnessTier {i + 1} for {def.Type}.");
                Assert.IsGreater(def.MaxHp, prevHp, $"HP must strictly increase at {def.Type}.");
                Assert.IsGreater(def.RegenDurationSeconds, prevRegen, $"RegenDuration must strictly increase at {def.Type}.");

                string key = expectedOrder[i].ToString().ToLowerInvariant();
                Assert.AreEqual("raw_" + key, def.RawItemId);
                Assert.AreEqual("plank_" + key, def.ProcessedItemId);
                Assert.AreEqual(def.RawItemId, ItemCatalog.GetRawItemId(def.Type));
                Assert.AreEqual(def.ProcessedItemId, ItemCatalog.GetProcessedItemId(def.Type));
                Assert.IsNotNull(ItemCatalog.Get(def.RawItemId));
                Assert.IsNotNull(ItemCatalog.Get(def.ProcessedItemId));

                prevHp = def.MaxHp;
                prevRegen = def.RegenDurationSeconds;
            }
        }

        [TestMethod]
        public void All7Gems_ExactOrder_StrictlyIncreasingHpAndRegen()
        {
            ResourceType[] expectedOrder = new ResourceType[]
            {
                ResourceType.Amethyst,
                ResourceType.Garnet,
                ResourceType.Aquamarine,
                ResourceType.Topaz,
                ResourceType.Chrysoberyl,
                ResourceType.Ruby,
                ResourceType.Diamond
            };

            IReadOnlyList<ResourceDefinition> gems = ResourceCatalog.GetByCategory(ResourceCategory.Gem);
            Assert.AreEqual(7, gems.Count, "Expected exactly 7 gem types.");

            float prevHp = 0f;
            float prevRegen = 0f;

            for (int i = 0; i < expectedOrder.Length; i++)
            {
                ResourceDefinition def = gems[i];
                Assert.AreEqual(expectedOrder[i], def.Type, $"Gem index {i} mismatch.");
                Assert.AreEqual(ResourceCategory.Gem, def.Category);
                Assert.AreEqual(i + 1, def.HardnessTier, $"Expected HardnessTier {i + 1} for {def.Type}.");
                Assert.IsGreater(def.MaxHp, prevHp, $"HP must strictly increase at {def.Type}.");
                Assert.IsGreater(def.RegenDurationSeconds, prevRegen, $"RegenDuration must strictly increase at {def.Type}.");

                string key = expectedOrder[i].ToString().ToLowerInvariant();
                Assert.AreEqual("raw_" + key, def.RawItemId);
                Assert.AreEqual("polished_" + key, def.ProcessedItemId);
                Assert.AreEqual(def.RawItemId, ItemCatalog.GetRawItemId(def.Type));
                Assert.AreEqual(def.ProcessedItemId, ItemCatalog.GetProcessedItemId(def.Type));
                Assert.IsNotNull(ItemCatalog.Get(def.RawItemId));
                Assert.IsNotNull(ItemCatalog.Get(def.ProcessedItemId));

                prevHp = def.MaxHp;
                prevRegen = def.RegenDurationSeconds;
            }
        }

        [TestMethod]
        public void All7Ores_ExactOrder_StrictlyIncreasingHpAndRegen()
        {
            ResourceType[] expectedOrder = new ResourceType[]
            {
                ResourceType.Galena,
                ResourceType.Gold,
                ResourceType.Chalcopyrite,
                ResourceType.Hematite,
                ResourceType.Ilmenite,
                ResourceType.Wolframite,
                ResourceType.Chromite
            };

            IReadOnlyList<ResourceDefinition> ores = ResourceCatalog.GetByCategory(ResourceCategory.Ore);
            Assert.AreEqual(7, ores.Count, "Expected exactly 7 ore types.");

            float prevHp = 0f;
            float prevRegen = 0f;

            for (int i = 0; i < expectedOrder.Length; i++)
            {
                ResourceDefinition def = ores[i];
                Assert.AreEqual(expectedOrder[i], def.Type, $"Ore index {i} mismatch.");
                Assert.AreEqual(ResourceCategory.Ore, def.Category);
                Assert.AreEqual(i + 1, def.HardnessTier, $"Expected HardnessTier {i + 1} for {def.Type}.");
                Assert.IsGreater(def.MaxHp, prevHp, $"HP must strictly increase at {def.Type}.");
                Assert.IsGreater(def.RegenDurationSeconds, prevRegen, $"RegenDuration must strictly increase at {def.Type}.");

                string key = expectedOrder[i].ToString().ToLowerInvariant();
                Assert.AreEqual("raw_" + key, def.RawItemId);
                Assert.AreEqual("refined_" + key, def.ProcessedItemId);
                Assert.AreEqual(def.RawItemId, ItemCatalog.GetRawItemId(def.Type));
                Assert.AreEqual(def.ProcessedItemId, ItemCatalog.GetProcessedItemId(def.Type));
                Assert.IsNotNull(ItemCatalog.Get(def.RawItemId));
                Assert.IsNotNull(ItemCatalog.Get(def.ProcessedItemId));

                prevHp = def.MaxHp;
                prevRegen = def.RegenDurationSeconds;
            }
        }

        [TestMethod]
        public void CatalogTotals_MatchArchitectureContract()
        {
            Assert.AreEqual(21, ResourceCatalog.All.Count, "Expected 21 total resources.");
            Assert.AreEqual(21, ResourceCatalog.GetAllOrdered().Count);
            Assert.AreEqual(42, ItemCatalog.All.Count, "Expected 42 total items (21 raw + 21 processed).");
            Assert.AreEqual(21, ItemCatalog.GetByStage(ItemStage.Raw).Count);
            Assert.AreEqual(21, ItemCatalog.GetByStage(ItemStage.Processed).Count);
            Assert.AreEqual(13, MachineCatalog.All.Count, "Expected 13 placeable machines.");
            Assert.AreEqual(6, MachineCatalog.GetByCategory(MachineCategory.Conveyor).Count);
            Assert.AreEqual(3, MachineCatalog.GetByCategory(MachineCategory.Processor).Count);
            Assert.AreEqual(3, MachineCatalog.GetByCategory(MachineCategory.Harvester).Count);
            Assert.AreEqual(1, MachineCatalog.GetByCategory(MachineCategory.Storage).Count);
            Assert.AreEqual(21, RecipeCatalog.ProcessingRecipes.Count, "Expected 21 processing recipes.");
            Assert.AreEqual(13, RecipeCatalog.MachineRecipes.Count, "Expected 13 machine crafting recipes.");
            Assert.AreEqual(7, RecipeCatalog.Milestones.Count, "Expected 7 progression milestones.");
        }

        [TestMethod]
        public void ResourceNode_DepletionAndExactSameTileRegeneration_HarderTakesLonger()
        {
            var grid = new TileGrid(16, 16);

            // Place softest and hardest from each category on exact fixed tiles
            var testPairs = new (ResourceType Soft, ResourceType Hard)[]
            {
                (ResourceType.Aspen, ResourceType.Ebony),
                (ResourceType.Amethyst, ResourceType.Diamond),
                (ResourceType.Galena, ResourceType.Chromite)
            };

            for (int i = 0; i < testPairs.Length; i++)
            {
                GridPos softPos = new GridPos(2 + i * 2, 4);
                GridPos hardPos = new GridPos(2 + i * 2, 8);

                var softNode = new ResourceNode(softPos, testPairs[i].Soft);
                var hardNode = new ResourceNode(hardPos, testPairs[i].Hard);
                grid.SetResource(softPos, softNode);
                grid.SetResource(hardPos, hardNode);

                Assert.IsGreater(hardNode.MaxHp, softNode.MaxHp, $"{hardNode.ResourceType} should have higher HP than {softNode.ResourceType}.");
                Assert.IsGreater(hardNode.RegenDuration, softNode.RegenDuration, $"{hardNode.ResourceType} should take longer to regen than {softNode.ResourceType}.");

                // Partial damage should not deplete
                bool softDepleted = softNode.ApplyDamage(softNode.MaxHp * 0.4f, out int partialYield);
                Assert.IsFalse(softDepleted);
                Assert.AreEqual(0, partialYield);
                Assert.IsFalse(softNode.IsDepleted);
                Assert.IsGreater(softNode.CurrentHp, 0f);

                // Deplete both nodes completely
                Assert.IsTrue(softNode.ApplyDamage(softNode.MaxHp, out int softYield));
                Assert.IsGreater(softYield, 0);
                Assert.IsTrue(softNode.IsDepleted);
                Assert.AreEqual(0f, softNode.CurrentHp);

                Assert.IsTrue(hardNode.ApplyDamage(hardNode.MaxHp, out int hardYield));
                Assert.IsGreater(hardYield, 0);
                Assert.IsTrue(hardNode.IsDepleted);
                Assert.AreEqual(0f, hardNode.CurrentHp);

                // Damage while depleted yields nothing
                Assert.IsFalse(softNode.ApplyDamage(50f, out int wastedYield));
                Assert.AreEqual(0, wastedYield);

                // Tick just shy of soft regen duration -> both still depleted
                float halfSoft = softNode.RegenDuration * 0.5f;
                grid.TickResources(halfSoft);
                Assert.IsTrue(softNode.IsDepleted);
                Assert.IsTrue(hardNode.IsDepleted);
                Assert.Approximately(0.5f, softNode.RegenProgress, 0.01f);
                Assert.IsLess(hardNode.RegenProgress, softNode.RegenProgress, "Harder node should have lower regen progress at the same elapsed time.");

                // Finish soft regen duration -> soft regenerates at EXACT same tile, hard still depleted!
                grid.TickResources(softNode.RegenDuration - halfSoft + 0.01f);
                ResourceNode softAfter = grid.GetResource(softPos);
                Assert.IsNotNull(softAfter);
                Assert.AreEqual(softPos, softAfter.Position);
                Assert.AreEqual(testPairs[i].Soft, softAfter.ResourceType);
                Assert.IsFalse(softAfter.IsDepleted, "Soft node should have regenerated.");
                Assert.AreEqual(softAfter.MaxHp, softAfter.CurrentHp);
                Assert.AreEqual(1f, softAfter.RegenProgress);

                Assert.IsTrue(hardNode.IsDepleted, $"Hard node {hardNode.ResourceType} must still be depleted when {softNode.ResourceType} regenerated.");

                // Finish hard regen duration -> hard regenerates at EXACT same tile
                float remainingHard = hardNode.RegenDuration - hardNode.RegenTimer + 0.01f;
                grid.TickResources(remainingHard);
                ResourceNode hardAfter = grid.GetResource(hardPos);
                Assert.IsNotNull(hardAfter);
                Assert.AreEqual(hardPos, hardAfter.Position);
                Assert.AreEqual(testPairs[i].Hard, hardAfter.ResourceType);
                Assert.IsFalse(hardAfter.IsDepleted, "Hard node should regenerate after its full RegenDuration.");
                Assert.AreEqual(hardAfter.MaxHp, hardAfter.CurrentHp);
            }
        }

        [TestMethod]
        public void WorldGenerator_GuaranteesAll21Resources_NearbyTier1Starters_AndDeterminism()
        {
            int[] seeds = new int[] { 1337, 42, 9999, 2026 };
            (int W, int H)[] sizes = new (int, int)[] { (32, 32), (48, 48), (64, 48) };

            foreach (var size in sizes)
            {
                foreach (int seed in seeds)
                {
                    TileGrid grid = WorldGenerator.Generate(size.W, size.H, seed);
                    Assert.AreEqual(size.W, grid.Width);
                    Assert.AreEqual(size.H, grid.Height);

                    // 1. All 21 resource types must exist
                    HashSet<ResourceType> present = grid.GetPresentResourceTypes();
                    Assert.AreEqual(21, present.Count, $"Map {size.W}x{size.H} seed={seed} missing resource types.");
                    foreach (ResourceDefinition def in ResourceCatalog.GetAllOrdered())
                    {
                        Assert.IsTrue(present.Contains(def.Type), $"Missing {def.Type} on {size.W}x{size.H} seed={seed}.");
                    }

                    // 2. Central spawn clearing (at least 5x5 on >=32 maps) must be free of resources
                    GridPos center = grid.Center;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            GridPos p = new GridPos(center.X + dx, center.Y + dy);
                            Assert.IsFalse(grid.HasResource(p), $"Spawn clearing tile {p} should be open.");
                        }
                    }

                    // 3. Tier 1 starter resources (Aspen, Amethyst, Galena) must be nearby center
                    ResourceType[] starters = new ResourceType[] { ResourceType.Aspen, ResourceType.Amethyst, ResourceType.Galena };
                    foreach (ResourceType starter in starters)
                    {
                        Assert.IsTrue(grid.TryFindNearestResource(center, starter, out ResourceNode nearest),
                            $"Starter {starter} not found.");
                        int dist = center.ManhattanDistance(nearest.Position);
                        Assert.IsLessOrEqual(dist, 12,
                            $"Starter {starter} on {size.W}x{size.H} seed={seed} too far from spawn (dist={dist}).");
                    }
                }
            }

            // 4. Determinism check: generating twice with same seed produces identical world
            TileGrid a = WorldGenerator.Generate(48, 48, 1337);
            TileGrid b = WorldGenerator.Generate(48, 48, 1337);
            Assert.AreEqual(a.Resources.Count, b.Resources.Count);
            for (int y = 0; y < 48; y++)
            {
                for (int x = 0; x < 48; x++)
                {
                    var pos = new GridPos(x, y);
                    Assert.AreEqual(a.GetTerrain(pos), b.GetTerrain(pos), $"Terrain mismatch at {pos}.");
                    ResourceNode na = a.GetResource(pos);
                    ResourceNode nb = b.GetResource(pos);
                    Assert.AreEqual(na == null, nb == null, $"Resource presence mismatch at {pos}.");
                    if (na != null && nb != null)
                    {
                        Assert.AreEqual(na.ResourceType, nb.ResourceType, $"Resource type mismatch at {pos}.");
                    }
                }
            }
        }
    }
}
