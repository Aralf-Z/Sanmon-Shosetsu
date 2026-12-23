using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Editor
{
    internal sealed class HexMapExperiment : IFrameworkExperiment
    {
        private const int EXAMPLE_SEED = 238;
        private const int PREVIEW_LIMIT = 5000;

        private static readonly string[] _terrainNames = { "平原", "丘陵", "山地" };
        private static readonly string[] _landformNames = { "草原", "森林", "荒漠", "岩地", "雪地" };
        private static readonly string[] _layers = { "地貌", "地形", "地块" };

        public string Name => "程序化生成 / 六边形地图";

        private readonly HexMapPreview _preview = new();
        private int _seed = EXAMPLE_SEED;
        private int _count = 1000;
        private int _min = 1;
        private int _max = HexMapGenerator.MAX_CELLS_PER_PLOT;
        private int _layer;
        private HexMap _map;
        private string _summary;

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("生成参数", EditorStyles.boldLabel);
            _seed = EditorGUILayout.IntField("种子", _seed);
            _count = EditorGUILayout.IntField("地块数", _count);
            _min = EditorGUILayout.IntField("最少格数", _min);
            _max = EditorGUILayout.IntField("最多格数", _max);
            var invalid = _count < 1 || _count > PREVIEW_LIMIT || _min < 1 || _max > HexMapGenerator.MAX_CELLS_PER_PLOT || _min > _max;
            using (new EditorGUI.DisabledScope(invalid))
            {
                if (GUILayout.Button("生成地图", GUILayout.Height(26)))
                {
                    Generate();
                }
            }

            if (invalid)
            {
                EditorGUILayout.HelpBox($"预览支持 1–{PREVIEW_LIMIT} 块，每块 1–50 格，最少不能超过最多。", MessageType.Warning);
            }
        }

        private void Generate()
        {
            var watch = Stopwatch.StartNew();
            _map = HexMapGenerator.Generate(_seed, _count, _min, _max);
            watch.Stop();
            _summary = $"种子 {_map.Seed}    ·    {_map.Plots.Count:N0} 块    ·    {_map.CellCount:N0} 格    ·    数据生成 {watch.Elapsed.TotalMilliseconds:F1} ms";
            _preview.Build(_map, _layer);
        }

        private void DrawInspector()
        {
            if (GUILayout.Button("重置为七格草原示例"))
            {
                _seed = EXAMPLE_SEED;
                _count = 1000;
                _min = 1;
                _max = HexMapGenerator.MAX_CELLS_PER_PLOT;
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
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(215)))
            {
                var oldWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = 75;
                DrawSettings();
                DrawInspector();
                EditorGUIUtility.labelWidth = oldWidth;
            }

            using var content = new EditorGUILayout.VerticalScope();
            EditorGUILayout.LabelField(_summary, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                var layer = GUILayout.Toolbar(_layer, _layers);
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
            if (_layer < 2)
            {
                var names = _layer == 0
                    ? _landformNames
                    : _terrainNames;
                _preview.DrawLegend(_layer, names);
            }

            EditorGUILayout.LabelField("单击选择地块   ·   滚轮缩放   ·   右键拖动平移", EditorStyles.centeredGreyMiniLabel);
        }

        public void Dispose() => _preview.Dispose();
    }
}
