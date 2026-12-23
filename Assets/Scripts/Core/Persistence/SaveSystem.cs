using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PixelFactory.Core.Data;
using PixelFactory.Core.Grid;
using PixelFactory.Core.Simulation;

namespace PixelFactory.Core.Persistence
{
    /// <summary>
    /// Zero-dependency pure C# 9.0 / .NET Standard 2.1 JSON serializer and deserializer
    /// for <see cref="FactorySimulation"/>. Compiles identically in Unity 2022.3 LTS and .NET 8+.
    /// </summary>
    public static class SaveSystem
    {
        /// <summary>
        /// Schema version embedded in serialized save payloads.
        /// </summary>
        public const int CurrentFormatVersion = 1;

        /// <summary>
        /// Serializes the complete runtime state of <paramref name="sim"/> into a deterministic JSON string.
        /// </summary>
        public static string Serialize(FactorySimulation sim)
        {
            if (sim == null)
            {
                throw new ArgumentNullException(nameof(sim));
            }

            var writer = new JsonWriter();
            writer.BeginObject();

            writer.WriteProperty("version", CurrentFormatVersion);
            writer.WriteProperty("seed", sim.Seed);
            writer.WriteProperty("width", sim.Grid.Width);
            writer.WriteProperty("height", sim.Grid.Height);
            writer.WriteProperty("elapsedTime", sim.ElapsedTime);
            writer.WriteProperty("currentMilestoneTier", sim.CurrentMilestoneTier);
            writer.WriteProperty("nextInstanceId", sim.NextInstanceId);

            // Terrain (row-major flat array of TerrainType integer values)
            writer.WritePropertyName("terrain");
            writer.BeginArray();
            for (int y = 0; y < sim.Grid.Height; y++)
            {
                for (int x = 0; x < sim.Grid.Width; x++)
                {
                    writer.WriteInt((int)sim.Grid.GetTerrain(new GridPos(x, y)));
                }
            }
            writer.EndArray();

            // PlayerInventory (sorted by item ID for deterministic output)
            writer.WritePropertyName("playerInventory");
            WriteStringIntDictionary(writer, sim.PlayerInventory);

            // MachineInventory (sorted by MachineType enum value)
            writer.WritePropertyName("machineInventory");
            WriteMachineInventory(writer, sim.MachineInventory);

            // ResourceNodes (sorted deterministically by Y, then X)
            var nodes = new List<ResourceNode>(sim.Grid.Resources.Count);
            foreach (KeyValuePair<GridPos, ResourceNode> kvp in sim.Grid.Resources)
            {
                if (kvp.Value != null)
                {
                    nodes.Add(kvp.Value);
                }
            }
            nodes.Sort(CompareResourceNodes);

            writer.WritePropertyName("resourceNodes");
            writer.BeginArray();
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                writer.BeginObject();
                writer.WriteProperty("x", node.Position.X);
                writer.WriteProperty("y", node.Position.Y);
                writer.WriteProperty("type", node.ResourceType.ToString());
                writer.WriteProperty("maxHp", node.MaxHp);
                writer.WriteProperty("currentHp", node.CurrentHp);
                writer.WriteProperty("isDepleted", node.IsDepleted);
                writer.WriteProperty("regenTimer", node.RegenTimer);
                writer.WriteProperty("regenDuration", node.RegenDuration);
                writer.WriteProperty("baseYield", node.BaseYield);
                writer.EndObject();
            }
            writer.EndArray();

            // Placed Machines (sorted deterministically by InstanceId, then Y, then X)
            var machines = new List<MachineInstance>(sim.Machines.Count);
            foreach (KeyValuePair<GridPos, MachineInstance> kvp in sim.Machines)
            {
                if (kvp.Value != null)
                {
                    machines.Add(kvp.Value);
                }
            }
            machines.Sort(CompareMachines);

            writer.WritePropertyName("machines");
            writer.BeginArray();
            for (int i = 0; i < machines.Count; i++)
            {
                WriteMachine(writer, machines[i]);
            }
            writer.EndArray();

            // Metrics
            writer.WritePropertyName("metrics");
            writer.BeginObject();
            FactoryMetrics metrics = sim.Metrics;
            writer.WriteProperty("totalHarvested", metrics != null ? metrics.TotalHarvested : 0L);
            writer.WriteProperty("totalProcessed", metrics != null ? metrics.TotalProcessed : 0L);
            writer.WriteProperty("totalStored", metrics != null ? metrics.TotalStored : 0L);
            writer.WriteProperty("totalMachinesCrafted", metrics != null ? metrics.TotalMachinesCrafted : 0L);
            writer.WriteProperty("totalUpgradesPurchased", metrics != null ? metrics.TotalUpgradesPurchased : 0L);
            writer.WriteProperty("totalValueProduced", metrics != null ? metrics.TotalValueProduced : 0.0);
            writer.WriteProperty("totalProcessedValue", metrics != null ? metrics.TotalProcessedValue : 0.0);
            writer.WriteProperty("elapsedTime", metrics != null ? metrics.ElapsedTime : sim.ElapsedTime);
            writer.WriteProperty("unlockedMilestoneTier", metrics != null ? metrics.UnlockedMilestoneTier : sim.CurrentMilestoneTier);
            writer.WriteProperty("totalMachineUpgradeLevels", sim.GetTotalMachineUpgradeLevels());
            writer.EndObject();

            writer.EndObject();
            return writer.ToString();
        }

        /// <summary>
        /// Reconstructs an exact <see cref="FactorySimulation"/> from a JSON string produced by <see cref="Serialize"/>.
        /// Throws <see cref="ArgumentException"/> or <see cref="FormatException"/> on invalid input.
        /// </summary>
        public static FactorySimulation Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Save JSON cannot be null or empty.", nameof(json));
            }

            object parsed = JsonParser.Parse(json);
            if (!(parsed is Dictionary<string, object> root))
            {
                throw new FormatException("Save JSON root must be an object.");
            }

            int seed = ReadInt(root, "seed", 1337);
            int width = ReadInt(root, "width", 0);
            int height = ReadInt(root, "height", 0);
            if (width <= 0 || height <= 0)
            {
                throw new FormatException("Save JSON must specify positive grid width and height.");
            }

            float elapsedTime = ReadFloat(root, "elapsedTime", 0f);
            int currentMilestoneTier = ReadInt(root, "currentMilestoneTier", 0);
            int nextInstanceId = ReadInt(root, "nextInstanceId", 1);

            // Reconstruct TileGrid terrain
            TileGrid grid;
            if (TryGetArray(root, "terrain", out List<object> terrainArray) && terrainArray.Count == width * height)
            {
                grid = new TileGrid(width, height);
                int idx = 0;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        TerrainType terrain = ParseEnumValue(terrainArray[idx++], TerrainType.Grass);
                        grid.SetTerrain(new GridPos(x, y), terrain);
                    }
                }
            }
            else
            {
                // Fallback: regenerate deterministic terrain from seed and clear generated resources before restoring saved nodes.
                grid = WorldGenerator.Generate(width, height, seed);
                var existingPositions = new List<GridPos>(grid.Resources.Keys);
                for (int i = 0; i < existingPositions.Count; i++)
                {
                    grid.RemoveResource(existingPositions[i]);
                }
            }

            // Reconstruct ResourceNodes
            if (TryGetArray(root, "resourceNodes", out List<object> nodeArray))
            {
                for (int i = 0; i < nodeArray.Count; i++)
                {
                    if (!(nodeArray[i] is Dictionary<string, object> nodeObj))
                    {
                        continue;
                    }

                    int x = ReadInt(nodeObj, "x", -1);
                    int y = ReadInt(nodeObj, "y", -1);
                    var pos = new GridPos(x, y);
                    if (!grid.InBounds(pos))
                    {
                        continue;
                    }

                    if (!TryReadEnum(nodeObj, "type", out ResourceType resourceType))
                    {
                        throw new FormatException("Invalid or missing ResourceType on resource node at " + pos + ".");
                    }

                    ResourceNode node;
                    float maxHp = ReadFloat(nodeObj, "maxHp", -1f);
                    float regenDuration = ReadFloat(nodeObj, "regenDuration", -1f);
                    int baseYield = ReadInt(nodeObj, "baseYield", 0);

                    if (maxHp > 0f && regenDuration >= 0f && baseYield > 0)
                    {
                        node = new ResourceNode(pos, resourceType, maxHp, regenDuration, baseYield);
                    }
                    else
                    {
                        node = new ResourceNode(pos, resourceType);
                    }

                    float currentHp = ReadFloat(nodeObj, "currentHp", node.MaxHp);
                    bool isDepleted = ReadBool(nodeObj, "isDepleted", false);
                    float regenTimer = ReadFloat(nodeObj, "regenTimer", 0f);
                    node.RestoreState(currentHp, isDepleted, regenTimer);
                    grid.SetResource(pos, node);
                }
            }

            // Reconstruct PlayerInventory
            var playerInventory = new Dictionary<string, int>(StringComparer.Ordinal);
            if (TryGetObject(root, "playerInventory", out Dictionary<string, object> playerInvObj))
            {
                foreach (KeyValuePair<string, object> kvp in playerInvObj)
                {
                    int amount = ConvertToInt(kvp.Value, 0);
                    if (!string.IsNullOrEmpty(kvp.Key) && amount > 0)
                    {
                        playerInventory[kvp.Key] = amount;
                    }
                }
            }

            // Reconstruct MachineInventory
            var machineInventory = new Dictionary<MachineType, int>();
            if (TryGetObject(root, "machineInventory", out Dictionary<string, object> machineInvObj))
            {
                foreach (KeyValuePair<string, object> kvp in machineInvObj)
                {
                    int amount = ConvertToInt(kvp.Value, 0);
                    if (amount > 0 && TryParseEnumFromString(kvp.Key, out MachineType machineType))
                    {
                        machineInventory[machineType] = amount;
                    }
                }
            }

            // Reconstruct placed Machines
            var machines = new List<MachineInstance>();
            if (TryGetArray(root, "machines", out List<object> machinesArray))
            {
                for (int i = 0; i < machinesArray.Count; i++)
                {
                    if (!(machinesArray[i] is Dictionary<string, object> machineObj))
                    {
                        continue;
                    }

                    MachineInstance machine = ReadMachine(machineObj);
                    if (grid.InBounds(machine.Position))
                    {
                        machines.Add(machine);
                    }
                }
            }

            // Assemble FactorySimulation via CreateForRestore + RestoreState
            FactorySimulation sim = FactorySimulation.CreateForRestore(
                grid,
                seed,
                currentMilestoneTier,
                elapsedTime,
                nextInstanceId);

            sim.RestoreState(
                grid,
                seed,
                currentMilestoneTier,
                elapsedTime,
                nextInstanceId,
                machines,
                playerInventory,
                machineInventory);

            // Reconstruct Metrics
            if (TryGetObject(root, "metrics", out Dictionary<string, object> metricsObj))
            {
                long totalHarvested = ReadLong(metricsObj, "totalHarvested", 0L);
                long totalProcessed = ReadLong(metricsObj, "totalProcessed", 0L);
                long totalStored = ReadLong(metricsObj, "totalStored", 0L);
                long totalMachinesCrafted = ReadLong(metricsObj, "totalMachinesCrafted", 0L);
                long totalUpgradesPurchased = ReadLong(metricsObj, "totalUpgradesPurchased", 0L);
                double totalValueProduced = ReadDouble(metricsObj, "totalValueProduced", 0.0);
                double totalProcessedValue = ReadDouble(metricsObj, "totalProcessedValue", 0.0);
                float metricsElapsed = ReadFloat(metricsObj, "elapsedTime", elapsedTime);
                int upgradeLevels = sim.GetTotalMachineUpgradeLevels();

                sim.Metrics.RestoreTotals(
                    totalHarvested,
                    totalProcessed,
                    totalStored,
                    totalMachinesCrafted,
                    totalUpgradesPurchased,
                    totalValueProduced,
                    totalProcessedValue,
                    metricsElapsed,
                    sim.CurrentMilestoneTier,
                    upgradeLevels);
            }

            return sim;
        }

        /// <summary>
        /// Attempts to deserialize <paramref name="json"/> without throwing exceptions.
        /// </summary>
        public static bool TryDeserialize(string json, out FactorySimulation simulation, out string error)
        {
            try
            {
                simulation = Deserialize(json);
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                simulation = null;
                error = ex.Message;
                return false;
            }
        }

        private static void WriteMachine(JsonWriter writer, MachineInstance machine)
        {
            writer.BeginObject();
            writer.WriteProperty("instanceId", machine.InstanceId);
            writer.WriteProperty("type", machine.Type.ToString());
            writer.WriteProperty("x", machine.Position.X);
            writer.WriteProperty("y", machine.Position.Y);
            writer.WriteProperty("facing", machine.Facing.ToString());
            writer.WriteProperty("speedLevel", machine.SpeedLevel);
            writer.WriteProperty("efficiencyLevel", machine.EfficiencyLevel);
            writer.WriteProperty("bridgeLength", machine.BridgeLength);
            writer.WriteProperty("actionProgress", machine.ActionProgress);
            writer.WriteProperty("activeRecipeId", machine.ActiveRecipeId);
            writer.WriteProperty("bonusYieldAccumulator", machine.BonusYieldAccumulator);
            writer.WriteProperty("splitterNextOutputIndex", machine.SplitterNextOutputIndex);
            writer.WriteProperty("combinerNextInputIndex", machine.CombinerNextInputIndex);

            writer.WritePropertyName("inputBuffer");
            WriteStringIntDictionary(writer, machine.InputBuffer);

            writer.WritePropertyName("outputBuffer");
            WriteStringIntDictionary(writer, machine.OutputBuffer);

            writer.WritePropertyName("beltItems");
            writer.BeginArray();
            for (int i = 0; i < machine.BeltItems.Count; i++)
            {
                ConveyorItem item = machine.BeltItems[i];
                if (item == null || string.IsNullOrEmpty(item.ItemId))
                {
                    continue;
                }

                writer.BeginObject();
                writer.WriteProperty("itemId", item.ItemId);
                writer.WriteProperty("progress", item.Progress);
                writer.WriteProperty("entryDirection", item.EntryDirection.ToString());
                writer.WriteProperty("targetExitDirection", item.TargetExitDirection.ToString());
                writer.WriteProperty("stackCount", item.StackCount);
                writer.EndObject();
            }
            writer.EndArray();

            writer.EndObject();
        }

        private static MachineInstance ReadMachine(Dictionary<string, object> obj)
        {
            if (!TryReadEnum(obj, "type", out MachineType machineType))
            {
                throw new FormatException("Invalid or missing MachineType in saved machine.");
            }

            int instanceId = ReadInt(obj, "instanceId", 1);
            int x = ReadInt(obj, "x", 0);
            int y = ReadInt(obj, "y", 0);
            Direction facing = ReadEnum(obj, "facing", Direction.North);
            int bridgeLength = ReadInt(obj, "bridgeLength", MachineCatalog.BridgeMinLength);

            var machine = new MachineInstance(
                instanceId,
                machineType,
                new GridPos(x, y),
                facing,
                bridgeLength);

            int speedLevel = ReadInt(obj, "speedLevel", 1);
            int efficiencyLevel = ReadInt(obj, "efficiencyLevel", 1);
            machine.SpeedLevel = speedLevel < 1 ? 1 : speedLevel;
            machine.EfficiencyLevel = efficiencyLevel < 1 ? 1 : efficiencyLevel;

            if (machineType == MachineType.ConveyorBridge)
            {
                machine.SetBridgeLength(bridgeLength);
            }
            else
            {
                machine.BridgeLength = 0;
            }

            machine.ActionProgress = ReadFloat(obj, "actionProgress", 0f);
            machine.ActiveRecipeId = ReadString(obj, "activeRecipeId", null);
            machine.BonusYieldAccumulator = ReadFloat(obj, "bonusYieldAccumulator", 0f);
            machine.SplitterNextOutputIndex = ReadInt(obj, "splitterNextOutputIndex", 0);
            machine.CombinerNextInputIndex = ReadInt(obj, "combinerNextInputIndex", 0);

            if (TryGetObject(obj, "inputBuffer", out Dictionary<string, object> inputBuf))
            {
                foreach (KeyValuePair<string, object> kvp in inputBuf)
                {
                    int amount = ConvertToInt(kvp.Value, 0);
                    if (!string.IsNullOrEmpty(kvp.Key) && amount > 0)
                    {
                        machine.AddToBuffer(machine.InputBuffer, kvp.Key, amount);
                    }
                }
            }

            if (TryGetObject(obj, "outputBuffer", out Dictionary<string, object> outputBuf))
            {
                foreach (KeyValuePair<string, object> kvp in outputBuf)
                {
                    int amount = ConvertToInt(kvp.Value, 0);
                    if (!string.IsNullOrEmpty(kvp.Key) && amount > 0)
                    {
                        machine.AddToBuffer(machine.OutputBuffer, kvp.Key, amount);
                    }
                }
            }

            if (TryGetArray(obj, "beltItems", out List<object> beltArray))
            {
                for (int i = 0; i < beltArray.Count; i++)
                {
                    if (!(beltArray[i] is Dictionary<string, object> itemObj))
                    {
                        continue;
                    }

                    string itemId = ReadString(itemObj, "itemId", null);
                    if (string.IsNullOrEmpty(itemId))
                    {
                        continue;
                    }

                    float progress = ReadFloat(itemObj, "progress", 0f);
                    Direction entryDir = ReadEnum(itemObj, "entryDirection", facing.Opposite());
                    Direction exitDir = ReadEnum(itemObj, "targetExitDirection", facing);
                    int stackCount = ReadInt(itemObj, "stackCount", 1);

                    machine.BeltItems.Add(new ConveyorItem(itemId, entryDir, exitDir, progress, stackCount));
                }
            }

            return machine;
        }

        private static void WriteStringIntDictionary(JsonWriter writer, Dictionary<string, int> dict)
        {
            writer.BeginObject();
            if (dict != null && dict.Count > 0)
            {
                var keys = new List<string>(dict.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    int value = dict[key];
                    if (!string.IsNullOrEmpty(key) && value > 0)
                    {
                        writer.WriteProperty(key, value);
                    }
                }
            }
            writer.EndObject();
        }

        private static void WriteMachineInventory(JsonWriter writer, Dictionary<MachineType, int> dict)
        {
            writer.BeginObject();
            if (dict != null && dict.Count > 0)
            {
                var keys = new List<MachineType>(dict.Keys);
                keys.Sort((a, b) => ((int)a).CompareTo((int)b));
                for (int i = 0; i < keys.Count; i++)
                {
                    MachineType key = keys[i];
                    int value = dict[key];
                    if (value > 0)
                    {
                        writer.WriteProperty(key.ToString(), value);
                    }
                }
            }
            writer.EndObject();
        }

        private static int CompareResourceNodes(ResourceNode a, ResourceNode b)
        {
            int cmpY = a.Position.Y.CompareTo(b.Position.Y);
            if (cmpY != 0)
            {
                return cmpY;
            }
            return a.Position.X.CompareTo(b.Position.X);
        }

        private static int CompareMachines(MachineInstance a, MachineInstance b)
        {
            int cmpId = a.InstanceId.CompareTo(b.InstanceId);
            if (cmpId != 0)
            {
                return cmpId;
            }
            int cmpY = a.Position.Y.CompareTo(b.Position.Y);
            if (cmpY != 0)
            {
                return cmpY;
            }
            return a.Position.X.CompareTo(b.Position.X);
        }

        private static bool TryGetObject(Dictionary<string, object> obj, string key, out Dictionary<string, object> value)
        {
            if (obj.TryGetValue(key, out object raw) && raw is Dictionary<string, object> dict)
            {
                value = dict;
                return true;
            }
            value = null;
            return false;
        }

        private static bool TryGetArray(Dictionary<string, object> obj, string key, out List<object> value)
        {
            if (obj.TryGetValue(key, out object raw) && raw is List<object> list)
            {
                value = list;
                return true;
            }
            value = null;
            return false;
        }

        private static string ReadString(Dictionary<string, object> obj, string key, string defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            return raw is string s ? s : Convert.ToString(raw, CultureInfo.InvariantCulture);
        }

        private static bool ReadBool(Dictionary<string, object> obj, string key, bool defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            if (raw is bool b)
            {
                return b;
            }
            if (raw is long l)
            {
                return l != 0L;
            }
            if (raw is double d)
            {
                return Math.Abs(d) > double.Epsilon;
            }
            if (raw is string s && bool.TryParse(s, out bool parsed))
            {
                return parsed;
            }
            return defaultValue;
        }

        private static int ReadInt(Dictionary<string, object> obj, string key, int defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            return ConvertToInt(raw, defaultValue);
        }

        private static long ReadLong(Dictionary<string, object> obj, string key, long defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            if (raw is long l)
            {
                return l;
            }
            if (raw is int i)
            {
                return i;
            }
            if (raw is double d)
            {
                return (long)Math.Round(d);
            }
            if (raw is string s && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
            {
                return parsed;
            }
            return defaultValue;
        }

        private static float ReadFloat(Dictionary<string, object> obj, string key, float defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            if (raw is double d)
            {
                return (float)d;
            }
            if (raw is long l)
            {
                return l;
            }
            if (raw is int i)
            {
                return i;
            }
            if (raw is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                return parsed;
            }
            return defaultValue;
        }

        private static double ReadDouble(Dictionary<string, object> obj, string key, double defaultValue)
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                return defaultValue;
            }
            if (raw is double d)
            {
                return d;
            }
            if (raw is long l)
            {
                return l;
            }
            if (raw is int i)
            {
                return i;
            }
            if (raw is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return parsed;
            }
            return defaultValue;
        }

        private static int ConvertToInt(object raw, int defaultValue)
        {
            if (raw is long l)
            {
                return (int)l;
            }
            if (raw is int i)
            {
                return i;
            }
            if (raw is double d)
            {
                return (int)Math.Round(d);
            }
            if (raw is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                return parsed;
            }
            return defaultValue;
        }

        private static TEnum ReadEnum<TEnum>(Dictionary<string, object> obj, string key, TEnum defaultValue)
            where TEnum : struct
        {
            return TryReadEnum(obj, key, out TEnum value) ? value : defaultValue;
        }

        private static bool TryReadEnum<TEnum>(Dictionary<string, object> obj, string key, out TEnum value)
            where TEnum : struct
        {
            if (!obj.TryGetValue(key, out object raw) || raw == null)
            {
                value = default(TEnum);
                return false;
            }
            return TryParseEnumObject(raw, out value);
        }

        private static TEnum ParseEnumValue<TEnum>(object raw, TEnum defaultValue)
            where TEnum : struct
        {
            return TryParseEnumObject(raw, out TEnum parsed) ? parsed : defaultValue;
        }

        private static bool TryParseEnumObject<TEnum>(object raw, out TEnum value)
            where TEnum : struct
        {
            if (raw is string s)
            {
                return TryParseEnumFromString(s, out value);
            }

            if (raw is long l)
            {
                int intVal = (int)l;
                if (Enum.IsDefined(typeof(TEnum), intVal))
                {
                    value = (TEnum)Enum.ToObject(typeof(TEnum), intVal);
                    return true;
                }
            }
            else if (raw is double d)
            {
                int intVal = (int)Math.Round(d);
                if (Enum.IsDefined(typeof(TEnum), intVal))
                {
                    value = (TEnum)Enum.ToObject(typeof(TEnum), intVal);
                    return true;
                }
            }

            value = default(TEnum);
            return false;
        }

        private static bool TryParseEnumFromString<TEnum>(string text, out TEnum value)
            where TEnum : struct
        {
            if (string.IsNullOrEmpty(text))
            {
                value = default(TEnum);
                return false;
            }

            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric))
            {
                if (Enum.IsDefined(typeof(TEnum), numeric))
                {
                    value = (TEnum)Enum.ToObject(typeof(TEnum), numeric);
                    return true;
                }
                value = default(TEnum);
                return false;
            }

            if (Enum.TryParse(text, ignoreCase: true, out value) && Enum.IsDefined(typeof(TEnum), value))
            {
                return true;
            }

            value = default(TEnum);
            return false;
        }

        /// <summary>
        /// Compact, allocation-friendly RFC 8259 JSON writer using invariant culture formatting.
        /// </summary>
        private sealed class JsonWriter
        {
            private readonly StringBuilder _sb = new StringBuilder(4096);
            private readonly Stack<bool> _needsCommaStack = new Stack<bool>();
            private bool _expectingPropertyValue;

            public void BeginObject()
            {
                WritePrefixIfNeeded();
                _sb.Append('{');
                _needsCommaStack.Push(false);
            }

            public void EndObject()
            {
                _needsCommaStack.Pop();
                _sb.Append('}');
            }

            public void BeginArray()
            {
                WritePrefixIfNeeded();
                _sb.Append('[');
                _needsCommaStack.Push(false);
            }

            public void EndArray()
            {
                _needsCommaStack.Pop();
                _sb.Append(']');
            }

            public void WritePropertyName(string name)
            {
                if (_needsCommaStack.Count > 0)
                {
                    bool needsComma = _needsCommaStack.Pop();
                    if (needsComma)
                    {
                        _sb.Append(',');
                    }
                    _needsCommaStack.Push(true);
                }

                WriteEscapedString(name ?? string.Empty);
                _sb.Append(':');
                _expectingPropertyValue = true;
            }

            public void WriteProperty(string name, string value)
            {
                WritePropertyName(name);
                if (value == null)
                {
                    WriteNull();
                }
                else
                {
                    WriteString(value);
                }
            }

            public void WriteProperty(string name, int value)
            {
                WritePropertyName(name);
                WriteInt(value);
            }

            public void WriteProperty(string name, long value)
            {
                WritePropertyName(name);
                WriteLong(value);
            }

            public void WriteProperty(string name, float value)
            {
                WritePropertyName(name);
                WriteFloat(value);
            }

            public void WriteProperty(string name, double value)
            {
                WritePropertyName(name);
                WriteDouble(value);
            }

            public void WriteProperty(string name, bool value)
            {
                WritePropertyName(name);
                WriteBool(value);
            }

            public void WriteString(string value)
            {
                WritePrefixIfNeeded();
                if (value == null)
                {
                    _sb.Append("null");
                }
                else
                {
                    WriteEscapedString(value);
                }
            }

            public void WriteInt(int value)
            {
                WritePrefixIfNeeded();
                _sb.Append(value.ToString(CultureInfo.InvariantCulture));
            }

            public void WriteLong(long value)
            {
                WritePrefixIfNeeded();
                _sb.Append(value.ToString(CultureInfo.InvariantCulture));
            }

            public void WriteFloat(float value)
            {
                WritePrefixIfNeeded();
                if (float.IsNaN(value) || float.IsInfinity(value))
                {
                    _sb.Append('0');
                }
                else
                {
                    _sb.Append(value.ToString("G9", CultureInfo.InvariantCulture));
                }
            }

            public void WriteDouble(double value)
            {
                WritePrefixIfNeeded();
                if (double.IsNaN(value) || double.IsInfinity(value))
                {
                    _sb.Append('0');
                }
                else
                {
                    _sb.Append(value.ToString("G17", CultureInfo.InvariantCulture));
                }
            }

            public void WriteBool(bool value)
            {
                WritePrefixIfNeeded();
                _sb.Append(value ? "true" : "false");
            }

            public void WriteNull()
            {
                WritePrefixIfNeeded();
                _sb.Append("null");
            }

            public override string ToString()
            {
                return _sb.ToString();
            }

            private void WritePrefixIfNeeded()
            {
                if (_expectingPropertyValue)
                {
                    _expectingPropertyValue = false;
                    return;
                }

                if (_needsCommaStack.Count > 0)
                {
                    bool needsComma = _needsCommaStack.Pop();
                    if (needsComma)
                    {
                        _sb.Append(',');
                    }
                    _needsCommaStack.Push(true);
                }
            }

            private void WriteEscapedString(string value)
            {
                _sb.Append('"');
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '"':
                            _sb.Append("\\\"");
                            break;
                        case '\\':
                            _sb.Append("\\\\");
                            break;
                        case '\b':
                            _sb.Append("\\b");
                            break;
                        case '\f':
                            _sb.Append("\\f");
                            break;
                        case '\n':
                            _sb.Append("\\n");
                            break;
                        case '\r':
                            _sb.Append("\\r");
                            break;
                        case '\t':
                            _sb.Append("\\t");
                            break;
                        default:
                            if (c < 0x20)
                            {
                                _sb.Append("\\u");
                                _sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                _sb.Append(c);
                            }
                            break;
                    }
                }
                _sb.Append('"');
            }
        }

        /// <summary>
        /// Strict RFC 8259 recursive-descent JSON parser with full string escaping,
        /// 64-bit integer precision, floating-point support, and depth guard.
        /// </summary>
        private sealed class JsonParser
        {
            private const int MaxDepth = 64;

            private readonly string _json;
            private int _pos;

            private JsonParser(string json)
            {
                _json = json;
                _pos = 0;
            }

            public static object Parse(string json)
            {
                var parser = new JsonParser(json);
                parser.SkipWhitespace();
                object value = parser.ParseValue(0);
                parser.SkipWhitespace();
                if (parser._pos != parser._json.Length)
                {
                    throw new FormatException("Unexpected trailing character '" + parser._json[parser._pos] + "' at position " + parser._pos + ".");
                }
                return value;
            }

            private object ParseValue(int depth)
            {
                if (depth > MaxDepth)
                {
                    throw new FormatException("JSON nesting exceeded maximum depth of " + MaxDepth + ".");
                }

                SkipWhitespace();
                if (_pos >= _json.Length)
                {
                    throw new FormatException("Unexpected end of JSON input at position " + _pos + ".");
                }

                char c = _json[_pos];
                switch (c)
                {
                    case '{':
                        return ParseObject(depth + 1);
                    case '[':
                        return ParseArray(depth + 1);
                    case '"':
                        return ParseString();
                    case 't':
                        return ParseLiteral("true", true);
                    case 'f':
                        return ParseLiteral("false", false);
                    case 'n':
                        return ParseLiteral("null", null);
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                        {
                            return ParseNumber();
                        }
                        throw new FormatException("Unexpected character '" + c + "' at position " + _pos + ".");
                }
            }

            private Dictionary<string, object> ParseObject(int depth)
            {
                Expect('{');
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();

                if (Peek('}'))
                {
                    _pos++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (!Peek('"'))
                    {
                        throw new FormatException("Expected string property name at position " + _pos + ".");
                    }

                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    object val = ParseValue(depth);
                    dict[key] = val;

                    SkipWhitespace();
                    if (Peek(','))
                    {
                        _pos++;
                        continue;
                    }
                    if (Peek('}'))
                    {
                        _pos++;
                        return dict;
                    }

                    throw new FormatException("Expected ',' or '}' in object at position " + _pos + ".");
                }
            }

            private List<object> ParseArray(int depth)
            {
                Expect('[');
                var list = new List<object>();
                SkipWhitespace();

                if (Peek(']'))
                {
                    _pos++;
                    return list;
                }

                while (true)
                {
                    list.Add(ParseValue(depth));
                    SkipWhitespace();

                    if (Peek(','))
                    {
                        _pos++;
                        continue;
                    }
                    if (Peek(']'))
                    {
                        _pos++;
                        return list;
                    }

                    throw new FormatException("Expected ',' or ']' in array at position " + _pos + ".");
                }
            }

            private string ParseString()
            {
                Expect('"');
                var sb = new StringBuilder();

                while (_pos < _json.Length)
                {
                    char c = _json[_pos++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (_pos >= _json.Length)
                        {
                            throw new FormatException("Unterminated escape sequence in JSON string.");
                        }

                        char esc = _json[_pos++];
                        switch (esc)
                        {
                            case '"':
                                sb.Append('"');
                                break;
                            case '\\':
                                sb.Append('\\');
                                break;
                            case '/':
                                sb.Append('/');
                                break;
                            case 'b':
                                sb.Append('\b');
                                break;
                            case 'f':
                                sb.Append('\f');
                                break;
                            case 'n':
                                sb.Append('\n');
                                break;
                            case 'r':
                                sb.Append('\r');
                                break;
                            case 't':
                                sb.Append('\t');
                                break;
                            case 'u':
                                sb.Append(ParseUnicodeEscape());
                                break;
                            default:
                                throw new FormatException("Invalid escape character '\\" + esc + "' at position " + (_pos - 1) + ".");
                        }
                    }
                    else if (c < 0x20)
                    {
                        throw new FormatException("Unescaped control character in JSON string at position " + (_pos - 1) + ".");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                throw new FormatException("Unterminated JSON string.");
            }

            private char ParseUnicodeEscape()
            {
                if (_pos + 4 > _json.Length)
                {
                    throw new FormatException("Incomplete \\uXXXX escape at position " + _pos + ".");
                }

                int code = 0;
                for (int i = 0; i < 4; i++)
                {
                    char h = _json[_pos++];
                    int digit;
                    if (h >= '0' && h <= '9')
                    {
                        digit = h - '0';
                    }
                    else if (h >= 'a' && h <= 'f')
                    {
                        digit = 10 + (h - 'a');
                    }
                    else if (h >= 'A' && h <= 'F')
                    {
                        digit = 10 + (h - 'A');
                    }
                    else
                    {
                        throw new FormatException("Invalid hex digit '" + h + "' in \\uXXXX escape at position " + (_pos - 1) + ".");
                    }
                    code = (code << 4) | digit;
                }

                return (char)code;
            }

            private object ParseNumber()
            {
                int start = _pos;
                bool isFloat = false;

                if (_pos < _json.Length && _json[_pos] == '-')
                {
                    _pos++;
                }

                if (_pos >= _json.Length)
                {
                    throw new FormatException("Invalid JSON number at position " + start + ".");
                }

                if (_json[_pos] == '0')
                {
                    _pos++;
                }
                else if (_json[_pos] >= '1' && _json[_pos] <= '9')
                {
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                }
                else
                {
                    throw new FormatException("Invalid JSON number at position " + start + ".");
                }

                if (_pos < _json.Length && _json[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    int fracStart = _pos;
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                    if (_pos == fracStart)
                    {
                        throw new FormatException("Expected fractional digits in JSON number at position " + _pos + ".");
                    }
                }

                if (_pos < _json.Length && (_json[_pos] == 'e' || _json[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (_pos < _json.Length && (_json[_pos] == '+' || _json[_pos] == '-'))
                    {
                        _pos++;
                    }
                    int expStart = _pos;
                    while (_pos < _json.Length && _json[_pos] >= '0' && _json[_pos] <= '9')
                    {
                        _pos++;
                    }
                    if (_pos == expStart)
                    {
                        throw new FormatException("Expected exponent digits in JSON number at position " + _pos + ".");
                    }
                }

                string token = _json.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long longVal))
                {
                    return longVal;
                }

                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleVal))
                {
                    return doubleVal;
                }

                throw new FormatException("Unable to parse JSON number '" + token + "' at position " + start + ".");
            }

            private object ParseLiteral(string literal, object result)
            {
                if (_pos + literal.Length > _json.Length ||
                    string.Compare(_json, _pos, literal, 0, literal.Length, StringComparison.Ordinal) != 0)
                {
                    throw new FormatException("Expected '" + literal + "' at position " + _pos + ".");
                }
                _pos += literal.Length;
                return result;
            }

            private void SkipWhitespace()
            {
                while (_pos < _json.Length)
                {
                    char c = _json[_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                    {
                        _pos++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            private bool Peek(char expected)
            {
                return _pos < _json.Length && _json[_pos] == expected;
            }

            private void Expect(char expected)
            {
                if (_pos >= _json.Length || _json[_pos] != expected)
                {
                    throw new FormatException("Expected '" + expected + "' at position " + _pos + ".");
                }
                _pos++;
            }
        }
    }
}
