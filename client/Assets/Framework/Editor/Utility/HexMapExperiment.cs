using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Editor
{
    internal sealed class HexMapExperiment : IFrameworkExperiment
    {
        private const int EXAMPLE_SEED = 238;
        private const int PREVIEW_LIMIT = 10000;

        private static readonly string[] _terrainNames = { "平原", "丘陵", "山地", "海洋" };
        private static readonly string[] _landformNames = { "草原", "森林", "荒漠", "岩地", "雪地", "浅海", "深海", "海冰", "苔原", "雨林" };
        private static readonly string[] _massNames = { "海洋", "大陆", "岛屿" };
        private static readonly string[] _layers = { "地貌", "地形", "地块", "大陆与岛屿" };
        private static readonly string[] _freeLayers = { "地貌", "地形", "地块" };

        public string Name => _world
            ? "程序化生成 / 世界地图"
            : "程序化生成 / 自由拼接";

        private readonly HexMapPreview _preview = new();
        private int _seed = EXAMPLE_SEED;
        private readonly bool _world;
        private HexWorldSettings _settings;
        private Vector2 _scroll;
        private int _layer;
        private HexMap _map;
        private string _summary;
        private string _geography;

        internal HexMapExperiment(bool world)
        {
            _world = world;
            ResetSettings();
        }

        private void ResetSettings()
        {
            _seed = EXAMPLE_SEED;
            _settings = new HexWorldSettings();
            if (!_world)
            {
                _settings.PlotCount = 1000;
                _settings.MaxCells = 50;
            }
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("生成参数", EditorStyles.boldLabel);
            _seed = EditorGUILayout.IntField("种子", _seed);
            if (_world)
            {
                _settings.Width = EditorGUILayout.IntField("宽度（列）", _settings.Width);
                _settings.Height = EditorGUILayout.IntField("高度（行）", _settings.Height);
            }

            _settings.PlotCount = EditorGUILayout.IntField("地块总数", _settings.PlotCount);
            _settings.MinCells = EditorGUILayout.IntField("每块最少格", _settings.MinCells);
            _settings.MaxCells = EditorGUILayout.IntField("每块最多格", _settings.MaxCells);
            if (_world)
            {
                DrawClimate();
            }

            var error = GetError();
            using (new EditorGUI.DisabledScope(error != null))
            {
                if (GUILayout.Button("生成地图", GUILayout.Height(26)))
                {
                    Generate();
                }
            }

            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
        }

        private void DrawClimate()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("海陆与气候", EditorStyles.boldLabel);
            _settings.OceanPercent = EditorGUILayout.IntSlider("海洋目标 %", _settings.OceanPercent, 20, 90);
            _settings.ContinentCores = EditorGUILayout.IntSlider("大陆核心", _settings.ContinentCores, 1, 8);
            _settings.IslandPercent = EditorGUILayout.IntSlider("海岛预算 %", _settings.IslandPercent, 0, 40);
            _settings.Temperature = EditorGUILayout.IntSlider("气温", _settings.Temperature, 0, 100);
            _settings.Rainfall = EditorGUILayout.IntSlider("降水", _settings.Rainfall, 0, 100);
        }

        private string GetError()
        {
            if (_settings.PlotCount < 1 || _settings.PlotCount > PREVIEW_LIMIT) return $"预览支持 1–{PREVIEW_LIMIT} 块。";

            if (!_world)
            {
                if (_settings.MinCells < 1 || _settings.MaxCells > HexMapGenerator.MAX_CELLS_PER_PLOT || _settings.MinCells > _settings.MaxCells) return "每块 1–100 格，最少不能超过最多。";

                return null;
            }

            if (_settings.Width > 1024 || _settings.Height > 1024) return "预览宽高各不超过 1024 格。";

            return _settings.Validate();
        }

        private void Generate()
        {
            var watch = Stopwatch.StartNew();
            _map = _world
                ? HexMapGenerator.GenerateWorld(_seed, _settings)
                : HexMapGenerator.Generate(_seed, _settings.PlotCount, _settings.MinCells, _settings.MaxCells);
            watch.Stop();
            _summary = $"种子 {_map.Seed}    ·    {_map.Plots.Count:N0} 块    ·    {_map.CellCount:N0} 格    ·    数据生成 {watch.Elapsed.TotalMilliseconds:F1} ms";
            _preview.Build(_map, _layer);
            if (_world)
            {
                SummarizeWorld();
            }
        }

        private void SummarizeWorld()
        {
            var continents = new HashSet<int>();
            var islands = new HashSet<int>();
            var sea = 0;
            foreach (var plot in _map.Plots)
            {
                switch (plot.Landmass)
                {
                    case LandmassType.Continent:
                        continents.Add(plot.LandmassId);
                        break;
                    case LandmassType.Island:
                        islands.Add(plot.LandmassId);
                        break;
                    default:
                        sea += plot.Cells.Count;
                        break;
                }
            }

            _geography = $"{_map.Width} × {_map.Height}    ·    海洋 {sea * 100f / _map.CellCount:F1}%    ·    大陆 {continents.Count}    ·    岛屿 {islands.Count}    ·    东西相连";
        }

        private void DrawInspector()
        {
            var label = _world
                ? "重置为世界示例"
                : "重置为七格草原示例";
            if (GUILayout.Button(label))
            {
                ResetSettings();
                GUI.FocusControl(null);
                Generate();
            }

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("选中地块", EditorStyles.boldLabel);
            var id = EditorGUILayout.IntSlider("编号", _preview.Selected.Id, 1, _map.Plots.Count);
            _preview.Selected = _map.Plots[id - 1];
            var plot = _preview.Selected;
            EditorGUILayout.LabelField("格数", plot.Cells.Count.ToString());
            EditorGUILayout.LabelField("地形", _terrainNames[(int)plot.Terrain]);
            EditorGUILayout.LabelField("地貌", _landformNames[(int)plot.Landform]);
            if (_world && plot.LandmassId > 0)
            {
                EditorGUILayout.LabelField("所属陆地", $"{_massNames[(int)plot.Landmass]} #{plot.LandmassId}");
            }

            EditorGUILayout.LabelField("起点 (q, r)", $"({plot.Cells[0].Q}, {plot.Cells[0].R})");
            if (GUILayout.Button("定位地块"))
            {
                _preview.FocusSelection();
            }
        }

        public void Draw()
        {
            if (_map == null)
            {
                Generate();
            }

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
            EditorGUILayout.LabelField(_summary, EditorStyles.boldLabel);
            if (_world)
            {
                EditorGUILayout.LabelField(_geography);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var layers = _world
                    ? _layers
                    : _freeLayers;
                var layer = GUILayout.Toolbar(_layer, layers);
                if (layer != _layer)
                {
                    _layer = layer;
                    _preview.Colorize(layer);
                }

                if (GUILayout.Button("全图", GUILayout.Width(55)))
                {
                    _preview.ResetView();
                }
            }

            var rect = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            _preview.Draw(rect);
            if (_layer != 2)
            {
                var names = _layer switch { 0 => _landformNames, 1 => _terrainNames, _ => _massNames };
                _preview.DrawLegend(_layer, names);
            }

            EditorGUILayout.LabelField("单击选择地块   ·   滚轮缩放   ·   右键拖动平移", EditorStyles.centeredGreyMiniLabel);
        }

        public void Dispose() => _preview.Dispose();
    }
}
