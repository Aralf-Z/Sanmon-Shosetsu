using UnityEditor;
using UnityEngine;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Editor
{
    internal sealed class HexMapExperiment : IFrameworkExperiment
    {
        private const int EXAMPLE_SEED = 238;
        private const int PREVIEW_LIMIT = 10000;

        private static readonly string[] _terrainNames = { "Plain", "Hills", "Mountain", "Ocean" };
        private static readonly string[] _massNames = { "Ocean", "Continent", "Island" };
        private static readonly string[] _layers = { "Landform", "Terrain", "Plot", "Landmass" };
        private static readonly string[] _freeLayers = { "Landform", "Terrain", "Plot" };

        public string Name => _world ? "Procedural Generation / World Map" : "Procedural Generation / Free Tiling";

        private readonly HexMapPreview _preview = new();
        private int _seed = EXAMPLE_SEED;
        private readonly bool _world;
        private HexWorldSettings _settings;
        private Vector2 _scroll;
        private int _layer;
        private int _landformIndex;
        private HexMap _map;

        internal HexMapExperiment(bool world)
        {
            _world = world;
            ResetSettings();
        }

        private void ResetSettings()
        {
            _seed = EXAMPLE_SEED;
            _settings = new HexWorldSettings();
            _landformIndex = 0;
            if (!_world)
            {
                _settings.PlotCount = 1000;
                _settings.MaxCells = 50;
            }
        }

        private void DrawSettings()
        {
            _seed = EditorGUILayout.IntField("Seed", _seed);
            if (_world)
            {
                _settings.Width = EditorGUILayout.IntField("Width", _settings.Width);
                _settings.Height = EditorGUILayout.IntField("Height", _settings.Height);
            }

            _settings.PlotCount = EditorGUILayout.IntField("PlotCount", _settings.PlotCount);
            _settings.MinCells = EditorGUILayout.IntField("MinCells", _settings.MinCells);
            _settings.MaxCells = EditorGUILayout.IntField("MaxCells", _settings.MaxCells);
            if (_world)
            {
                _settings.OceanPercent = EditorGUILayout.IntSlider("OceanPercent", _settings.OceanPercent, 20, 90);
                _settings.ContinentCores = EditorGUILayout.IntSlider("ContinentCores", _settings.ContinentCores, 1, 8);
                _settings.IslandPercent = EditorGUILayout.IntSlider("IslandPercent", _settings.IslandPercent, 0, 40);
                _settings.Temperature = EditorGUILayout.IntSlider("Temperature", _settings.Temperature, 0, 100);
                _settings.Rainfall = EditorGUILayout.IntSlider("Rainfall", _settings.Rainfall, 0, 100);
                DrawLandforms();
            }

            var error = GetError();
            using (new EditorGUI.DisabledScope(error != null))
            {
                if (GUILayout.Button("Generate", GUILayout.Height(26))) Generate();
            }
        }

        private void DrawLandforms()
        {
            var landforms = _settings.Landforms;
            if (landforms.Count == 0) return;

            _landformIndex = Mathf.Clamp(_landformIndex, 0, landforms.Count - 1);
            var names = new string[landforms.Count];
            for (var i = 0; i < names.Length; i++) names[i] = landforms[i].Name;
            _landformIndex = EditorGUILayout.Popup("Landform", _landformIndex, names);
            var landform = landforms[_landformIndex];
            landform.Id = EditorGUILayout.TextField("ID", landform.Id);
            landform.Name = EditorGUILayout.TextField("Name", landform.Name);
            var color = new Color32((byte)(landform.Color >> 16), (byte)(landform.Color >> 8), (byte)landform.Color, 255);
            color = EditorGUILayout.ColorField("Color", color);
            landform.Color = (uint)(color.r << 16 | color.g << 8 | color.b);
            landform.MinLatitude = EditorGUILayout.Slider("MinLatitude", landform.MinLatitude, 0, 1);
            landform.MaxLatitude = EditorGUILayout.Slider("MaxLatitude", landform.MaxLatitude, 0, 1);
            landform.LatitudeFactor = EditorGUILayout.Slider("LatitudeFactor", landform.LatitudeFactor, 0, 1);
            landform.MinMoisture = EditorGUILayout.Slider("MinMoisture", landform.MinMoisture, 0, 1);
            landform.MaxMoisture = EditorGUILayout.Slider("MaxMoisture", landform.MaxMoisture, 0, 1);
            landform.MoistureFactor = EditorGUILayout.Slider("MoistureFactor", landform.MoistureFactor, 0, 1);

            for (var i = 0; i < TerrainCatalog.Items.Count; i++)
            {
                var terrain = TerrainCatalog.Items[i].Type;
                var factor = GetTerrainFactor(landform, terrain);
                factor.Value = EditorGUILayout.Slider(TerrainCatalog.Items[i].Name, factor.Value, 0, 1);
            }

            for (var i = 0; i < landforms.Count; i++)
            {
                if (i == _landformIndex) continue;
                var factor = GetNeighborFactor(landform, landforms[i].Id);
                factor.Value = EditorGUILayout.Slider(landforms[i].Name, factor.Value, 0, 1);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add"))
                {
                    var index = landforms.Count + 1;
                    var item = LandformDefinition.Create($"landform_{index}", $"Landform {index}", 0x808080);
                    item.TerrainFactors.Add(new TerrainFactor(TerrainType.Plain, 1));
                    landforms.Add(item);
                    _landformIndex = landforms.Count - 1;
                }

                using (new EditorGUI.DisabledScope(landforms.Count <= 1))
                {
                    if (GUILayout.Button("Remove"))
                    {
                        landforms.RemoveAt(_landformIndex);
                        _landformIndex = Mathf.Clamp(_landformIndex, 0, landforms.Count - 1);
                    }
                }
            }
        }

        private static TerrainFactor GetTerrainFactor(LandformDefinition landform, TerrainType terrain)
        {
            foreach (var factor in landform.TerrainFactors)
            {
                if (factor.Terrain == terrain) return factor;
            }

            var result = new TerrainFactor(terrain, 0);
            landform.TerrainFactors.Add(result);
            return result;
        }

        private static NeighborFactor GetNeighborFactor(LandformDefinition landform, string id)
        {
            foreach (var factor in landform.NeighborFactors)
            {
                if (factor.LandformId == id) return factor;
            }

            var result = new NeighborFactor(id, 1);
            landform.NeighborFactors.Add(result);
            return result;
        }

        private string GetError()
        {
            if (_settings.PlotCount < 1 || _settings.PlotCount > PREVIEW_LIMIT) return "Invalid";
            if (!_world)
            {
                if (_settings.MinCells < 1 || _settings.MaxCells > HexMapGenerator.MAX_CELLS_PER_PLOT || _settings.MinCells > _settings.MaxCells) return "Invalid";
                return null;
            }

            if (_settings.Width > 1024 || _settings.Height > 1024) return "Invalid";
            return _settings.Validate();
        }

        private void Generate()
        {
            _map = _world
                ? HexMapGenerator.GenerateWorld(_seed, _settings)
                : HexMapGenerator.Generate(_seed, _settings.PlotCount, _settings.MinCells, _settings.MaxCells);
            _preview.Build(_map, _layer);
        }

        private void DrawInspector()
        {
            if (GUILayout.Button("Reset"))
            {
                ResetSettings();
                GUI.FocusControl(null);
                Generate();
            }

            var id = EditorGUILayout.IntSlider("Plot", _preview.Selected.Id, 1, _map.Plots.Count);
            _preview.Selected = _map.Plots[id - 1];
            var plot = _preview.Selected;
            EditorGUILayout.LabelField("Cells", plot.Cells.Count.ToString());
            EditorGUILayout.LabelField("Terrain", TerrainCatalog.GetName(plot.Terrain));
            EditorGUILayout.LabelField("Landform", plot.Landform.Name);
            if (_world && plot.LandmassId > 0)
            {
                EditorGUILayout.LabelField("Landmass", $"{_massNames[(int)plot.Landmass]} #{plot.LandmassId}");
            }

            EditorGUILayout.LabelField("Origin", $"({plot.Cells[0].Q}, {plot.Cells[0].R})");
            if (GUILayout.Button("Focus")) _preview.FocusSelection();
        }

        public void Draw()
        {
            if (_map == null) Generate();

            using var body = new EditorGUILayout.HorizontalScope();
            using (var panel = new EditorGUILayout.ScrollViewScope(_scroll, EditorStyles.helpBox, GUILayout.Width(258)))
            {
                _scroll = panel.scrollPosition;
                var oldWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 88;
                DrawSettings();
                DrawInspector();
                EditorGUIUtility.labelWidth = oldWidth;
            }

            using var content = new EditorGUILayout.VerticalScope();
            using (new EditorGUILayout.HorizontalScope())
            {
                var layers = _world ? _layers : _freeLayers;
                var layer = GUILayout.Toolbar(_layer, layers);
                if (layer != _layer)
                {
                    _layer = layer;
                    _preview.Colorize(layer);
                }

                if (GUILayout.Button("Fit", GUILayout.Width(55))) _preview.ResetView();
            }

            var rect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            _preview.Draw(rect);
            if (_layer != 2)
            {
                var names = _layer switch
                {
                    0 => GetLandformNames(),
                    1 => _terrainNames,
                    _ => _massNames
                };
                _preview.DrawLegend(_layer, names, _layer == 0 ? GetLandformColors() : null);
            }
        }

        private string[] GetLandformNames()
        {
            var result = new string[_settings.Landforms.Count];
            for (var i = 0; i < result.Length; i++) result[i] = _settings.Landforms[i].Name;
            return result;
        }

        private Color32[] GetLandformColors()
        {
            var result = new Color32[_settings.Landforms.Count];
            for (var i = 0; i < result.Length; i++)
            {
                var color = _settings.Landforms[i].Color;
                result[i] = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
            }

            return result;
        }

        public void Dispose() => _preview.Dispose();
    }
}
