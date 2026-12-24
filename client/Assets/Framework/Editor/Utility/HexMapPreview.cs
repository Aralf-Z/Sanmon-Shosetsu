using System;
using UnityEditor;
using UnityEngine;
using Sanmon.Utility.ProceduralGeneration.Map;

namespace Sanmon.Editor
{
    // 预览使用一张纹理和对应的地块编号缓冲区. 重绘, 缩放和拾取均不遍历全图.
    internal sealed class HexMapPreview : IDisposable
    {
        private const float HALF_WIDTH = 0.8660254f;
        private const int MAX_RESOLUTION = 2048;

        private static readonly Color32[] _terrain =
        {
            new(161, 192, 107, 255), new(195, 148, 84, 255), new(145, 143, 156, 255), new(37, 87, 135, 255)
        };

        private static readonly Color32[] _landform =
        {
            new(155, 198, 97, 255), new(53, 137, 100, 255), new(237, 191, 110, 255), new(136, 112, 97, 255),
            new(249, 247, 233, 255), new(57, 162, 183, 255), new(26, 72, 121, 255), new(179, 221, 241, 255),
            new(165, 161, 126, 255), new(15, 94, 78, 255)
        };

        private static readonly Color32[] _landmass =
        {
            new(26, 72, 121, 255), new(157, 195, 111, 255), new(248, 174, 73, 255)
        };

        private static Vector2 Center(HexCoord cell) => new((2 * cell.Q + cell.R) * HALF_WIDTH, cell.R * 1.5f);

        internal HexPlot Selected { get; set; }

        private HexMap _map;
        private Texture2D _texture;
        private int[] _ids;
        private Vector2 _origin;
        private float _radius;
        private float _zoom;
        private Vector2 _offset; // 以纹理尺寸为单位的平移量.

        internal void DrawLegend(int layer, string[] names, Color32[] customColors = null)
        {
            var colors = customColors ?? (layer switch { 0 => _landform, 1 => _terrain, _ => _landmass });
            for (var start = 0; start < names.Length; start += 5)
            {
                using var row = new EditorGUILayout.HorizontalScope();
                GUILayout.FlexibleSpace();
                for (var i = start; i < Mathf.Min(start + 5, names.Length); i++)
                {
                    var rect = GUILayoutUtility.GetRect(10, 10, GUILayout.Width(10));
                    rect.y += 4;
                    EditorGUI.DrawRect(rect, colors[Mathf.Min(i, colors.Length - 1)]);
                    GUILayout.Label(names[i], EditorStyles.miniLabel, GUILayout.Width(42));
                }

                GUILayout.FlexibleSpace();
            }
        }

        internal void Build(HexMap map, int layer)
        {
            Dispose();
            _map = map;
            Selected = map.Plots[0];
            ResetView();

            var min = Vector2.zero;
            var max = Vector2.zero;
            foreach (var plot in map.Plots)
            {
                foreach (var cell in plot.Cells)
                {
                    var center = Center(cell);
                    min = Vector2.Min(min, center);
                    max = Vector2.Max(max, center);
                }
            }

            _origin = min - Vector2.one * 2;
            var size = max - min + Vector2.one * 4;
            if (map.WrapsEastWest)
            {
                _origin.x = -HALF_WIDTH;
                size.x = map.Width * 2 * HALF_WIDTH;
            }

            _radius = Mathf.Min(32, MAX_RESOLUTION / Mathf.Max(size.x, size.y));
            var width = Mathf.CeilToInt(size.x * _radius);
            if (map.WrapsEastWest)
            {
                _radius = width / size.x;
            }

            var height = Mathf.CeilToInt(size.y * _radius);
            _texture = new Texture2D(width, height, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
            _texture.wrapMode = TextureWrapMode.Clamp;
            if (map.WrapsEastWest)
            {
                _texture.wrapModeU = TextureWrapMode.Repeat;
            }

            _ids = new int[width * height];
            Rasterize(width);
            Colorize(layer);
        }

        internal void Colorize(int layer)
        {
            var palette = new Color32[_map.Plots.Count + 1];
            foreach (var plot in _map.Plots)
            {
                palette[plot.Id] = layer switch
                {
                    0 => ToColor(plot.Landform.Color),
                    1 => _terrain[(int)plot.Terrain],
                    3 => _landmass[(int)plot.Landmass],
                    _ => Color.HSVToRGB(plot.Id * 0.618034f % 1, 0.55f, 0.9f)
                };
            }

            var pixels = _texture.GetPixelData<Color32>(0);
            var width = _texture.width;
            for (var i = 0; i < _ids.Length; i++)
            {
                var id = _ids[i];
                var left = i % width == 0 ? i + width - 1 : i - 1;
                var border = id != 0 && (i < width || _ids[left] != id || _ids[i - width] != id);
                pixels[i] = border
                    ? (Color32)Color.Lerp(palette[id], Color.black, layer == 2 ? 0.65f : 0.22f)
                    : palette[id];
            }

            _texture.Apply();
        }

        private static Color32 ToColor(uint color)
        {
            return new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);
        }

        internal void ResetView()
        {
            _offset = Vector2.zero;
            _zoom = 1;
        }

        internal void FocusSelection()
        {
            var center = Vector2.zero;
            var anchor = Center(Selected.Cells[0]).x;
            foreach (var cell in Selected.Cells)
            {
                var point = Center(cell);
                if (_map.WrapsEastWest)
                {
                    var period = _map.Width * 2 * HALF_WIDTH;
                    point.x -= Mathf.Round((point.x - anchor) / period) * period;
                }

                center += point;
            }

            center = (center / Selected.Cells.Count - _origin) * _radius;
            _offset = new Vector2(0.5f - center.x / _texture.width, center.y / _texture.height - 0.5f);
            _zoom = Mathf.Clamp(_texture.height / (_radius * 18), 1, 32);
        }

        internal void Draw(Rect rect)
        {
            if (rect.width <= 1 || rect.height <= 1) return;

            EditorGUI.DrawRect(rect, new Color32(24, 33, 42, 255));
            var scale = Mathf.Min(rect.width / _texture.width, rect.height / _texture.height) * _zoom;
            var size = new Vector2(_texture.width, _texture.height) * scale;
            if (_map.WrapsEastWest)
            {
                var center = rect.center;
                rect.width = Mathf.Min(rect.width, size.x);
                rect.center = center;
                _offset.x -= Mathf.Round(_offset.x);
            }

            GUI.BeginGroup(rect);
            var image = new Rect((rect.size - size) * 0.5f + _offset * size, size);
            HandleInput(image, rect.size);
            var repeats = _map.WrapsEastWest ? 1 : 0;
            for (var i = -repeats; i <= repeats; i++)
            {
                var tile = image;
                tile.x += i * size.x;
                if (Event.current.type == EventType.Repaint && tile.xMax >= 0 && tile.xMin <= rect.width)
                {
                    GUI.DrawTexture(tile, _texture);
                    DrawSelection(tile, scale);
                }
            }

            GUI.EndGroup();
        }

        // 逐行填充尖顶六边形. 用半开区间分配共边上的像素.
        private void Rasterize(int width)
        {
            foreach (var plot in _map.Plots)
            {
                foreach (var cell in plot.Cells)
                {
                    var center = (Center(cell) - _origin) * _radius;
                    var start = Mathf.CeilToInt(center.y - _radius);
                    var end = Mathf.CeilToInt(center.y + _radius);
                    for (var y = start; y < end; y++)
                    {
                        var dy = Mathf.Abs(y - center.y);
                        var dx = HALF_WIDTH * Mathf.Min(_radius, 2 * (_radius - dy));
                        var left = Mathf.CeilToInt(center.x - dx);
                        var right = Mathf.CeilToInt(center.x + dx);
                        for (var x = left; x < right; x++)
                        {
                            var column = (x + width) % width;
                            _ids[y * width + column] = plot.Id;
                        }
                    }
                }
            }
        }

        private void HandleInput(Rect image, Vector2 size)
        {
            var evt = Event.current;
            var mouse = evt.mousePosition;
            if (!new Rect(Vector2.zero, size).Contains(mouse)) return;

            var uv = (mouse - image.position) / image.size;
            if (evt.type == EventType.ScrollWheel)
            {
                var next = Mathf.Clamp(_zoom * Mathf.Pow(1.1f, -evt.delta.y), 1, 32);
                _offset += (mouse - size * 0.5f) / image.size * (_zoom / next - 1);
                _zoom = next;
            }
            else if (evt.type == EventType.MouseDrag && evt.button == 1)
            {
                _offset += evt.delta / image.size;
            }
            else if (evt.type == EventType.MouseDown && evt.button == 0 && uv.y >= 0 && uv.y < 1)
            {
                if (_map.WrapsEastWest)
                {
                    uv.x = Mathf.Repeat(uv.x, 1);
                }
                else if (!image.Contains(mouse)) return;

                var x = Mathf.Clamp((int)(uv.x * _texture.width), 0, _texture.width - 1);
                var y = Mathf.Clamp((int)(uv.y * _texture.height), 0, _texture.height - 1);
                var id = _ids[(_texture.height - 1 - y) * _texture.width + x];
                if (id != 0)
                {
                    Selected = _map.Plots[id - 1];
                }
            }
            else
            {
                return;
            }

            evt.Use();
            GUI.changed = true;
        }

        private void DrawSelection(Rect image, float scale)
        {
            var vertices = new Vector3[7];
            var radius = _radius * scale;
            using var scope = new Handles.DrawingScope(new Color(1, 0.89f, 0.34f));
            foreach (var cell in Selected.Cells)
            {
                var offset = (Center(cell) - _origin) * radius;
                var center = new Vector2(image.x + offset.x, image.yMax - offset.y);
                for (var i = 0; i < 6; i++)
                {
                    var angle = (i + 0.5f) * Mathf.PI / 3;
                    vertices[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }

                vertices[6] = vertices[0];
                Handles.DrawAAPolyLine(2f, vertices);
            }
        }

        public void Dispose()
        {
            if (_texture)
            {
                UnityEngine.Object.DestroyImmediate(_texture);
            }

            _ids = null;
            _map = null;
            Selected = null;
        }
    }
}
