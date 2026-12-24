using System.Collections.Generic;

namespace Sanmon.Utility.ProceduralGeneration.Map
{
    /// <summary> 内置地形定义. 地形类型不在测试面板中增删. </summary>
    public static class TerrainCatalog
    {
        private static readonly TerrainDefinition[] _items =
        {
            new(TerrainType.Plain, "平原"),
            new(TerrainType.Hills, "丘陵"),
            new(TerrainType.Mountain, "山地"),
            new(TerrainType.Ocean, "海洋")
        };

        public static IReadOnlyList<TerrainDefinition> Items => _items;

        public static string GetName(TerrainType terrain)
        {
            foreach (var item in _items)
            {
                if (item.Type == terrain) return item.Name;
            }

            return terrain.ToString();
        }
    }

    public sealed class TerrainDefinition
    {
        public TerrainType Type { get; }

        public string Name { get; }

        internal TerrainDefinition(TerrainType type, string name)
        {
            Type = type;
            Name = name;
        }
    }
}
