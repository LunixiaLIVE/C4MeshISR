using Sandbox.ModAPI.Ingame;
using System;
using System.Text;
using VRage.Game.GUI.TextPanel;
using VRageMath;

namespace IngameScript
{
    // =============================================
    // LCD RENDERER (sprites, Monospace)
    // =============================================
    // Draws top-down: each Draw* call moves the cursor down one line.
    // Positions are offset into the visible viewport, so wide and corner LCDs line up
    // (their texture is bigger than the area you can see).
    public partial class Program
    {
        // A screen's colors. Status colors (Good/Warn/Crit/Lost) are the same in every theme.
        public class Theme
        {
            public Color Background, Title, Text, Label, Highlight, Line,
                         Good = new Color(0, 255, 120), Warn = new Color(255, 200, 0), Crit = new Color(255, 40, 0), Lost = new Color(70, 70, 70);

            public static readonly string[] Names = { "BLUE", "AMBER", "GREEN", "RED", "MONO" };

            public static Theme Get(string name)
            {
                switch (name)
                {
                    case "AMBER": return Make(255, 140, 0, 130, 70, 0, 255, 176, 0, 255, 230, 180, 80, 45, 0);
                    case "GREEN": return Make(0, 160, 60, 0, 90, 35, 50, 255, 100, 200, 255, 210, 0, 50, 20);
                    case "RED": return Make(150, 0, 0, 90, 0, 0, 220, 40, 40, 255, 120, 120, 60, 0, 0);
                    case "MONO": return Make(200, 200, 200, 110, 110, 110, 210, 210, 210, 255, 255, 255, 60, 60, 60);
                    default: return Make(0, 120, 255, 0, 60, 130, 0, 200, 255, 255, 255, 255, 0, 40, 80);
                }
            }

            // Title bar, Label, Text, Highlight, Line as R,G,B; background is black
            static Theme Make(params int[] c)
            {
                return new Theme
                {
                    Background = Color.Black,
                    Title = new Color(c[0], c[1], c[2]),
                    Label = new Color(c[3], c[4], c[5]),
                    Text = new Color(c[6], c[7], c[8]),
                    Highlight = new Color(c[9], c[10], c[11]),
                    Line = new Color(c[12], c[13], c[14]),
                };
            }
        }

        public class LCDRenderer
        {
            public Theme T;

            const float PAD = 8f;

            readonly IMyTextSurface _surface;
            MySpriteDrawFrame _frame;
            readonly Vector2 _size, _offset;
            readonly float _scale, _lineHeight;
            float _cursor;
            bool _open;

            public LCDRenderer(IMyTextSurface surface, float fontScale, Theme theme)
            {
                T = theme;
                _surface = surface;
                _scale = fontScale;
                _lineHeight = fontScale * 40f;
                _size = surface.SurfaceSize;
                _offset = (surface.TextureSize - surface.SurfaceSize) / 2f;

                // Only write properties that differ, so an open terminal isn't refreshed every cycle
                if (surface.ContentType != ContentType.SCRIPT) surface.ContentType = ContentType.SCRIPT;
                if (surface.Script != "") surface.Script = "";
                if (surface.ScriptBackgroundColor != T.Background) surface.ScriptBackgroundColor = T.Background;
            }

            public float Width { get { return _size.X; } }
            public float LineHeight { get { return _lineHeight; } }
            public float Scale { get { return _scale; } }

            // Lines that still fit, keeping room for a footer of `reserve` lines
            public int LinesLeft(int reserve)
            {
                return Math.Max(0, (int)((_size.Y - PAD - _cursor) / _lineHeight) - reserve);
            }

            public float CharWidth()
            {
                return _surface.MeasureStringInPixels(new StringBuilder("0"), "Monospace", _scale).X;
            }

            public void Begin()
            {
                _frame = _surface.DrawFrame();
                _cursor = PAD;
                _open = true;
                Rect(new Vector2(_size.X / 2f, _size.Y / 2f), _size, T.Background);
            }

            public void End()
            {
                if (!_open) return;
                _frame.Dispose();
                _open = false;
            }

            public void Header(string title, Color bar)
            {
                Rect(new Vector2(_size.X / 2f, _cursor + _lineHeight / 2f), new Vector2(_size.X, _lineHeight + 4f), bar);
                Text(title, new Vector2(_size.X / 2f, _cursor), T.Background, TextAlignment.CENTER);
                _cursor += _lineHeight + 4f;
            }

            public void Centered(string text, Color color)
            {
                Text(text, new Vector2(_size.X / 2f, _cursor), color, TextAlignment.CENTER);
                _cursor += _lineHeight;
            }

            public void Line(string text, Color color)
            {
                Text(text, new Vector2(PAD, _cursor), color, TextAlignment.LEFT);
                _cursor += _lineHeight;
            }

            public void Separator()
            {
                Rect(new Vector2(_size.X / 2f, _cursor + 2f), new Vector2(_size.X - PAD * 2f, 2f), T.Line);
                _cursor += 6f;
            }

            // widths are in pixels
            public void Row(string[] values, float[] widths, Color[] colors)
            {
                float x = PAD;
                for (int i = 0; i < values.Length; i++)
                {
                    Text(values[i], new Vector2(x, _cursor), colors != null && i < colors.Length ? colors[i] : T.Text, TextAlignment.LEFT);
                    x += widths[i];
                }
                _cursor += _lineHeight;
            }

            public void ColumnHeaders(string[] headers, float[] widths)
            {
                var colors = new Color[headers.Length];
                for (int i = 0; i < colors.Length; i++) colors[i] = T.Label;
                Row(headers, widths, colors);
                Separator();
            }

            // Pinned to the bottom edge, wherever the content above ends
            public void Footer(string text)
            {
                float y = _size.Y - PAD - _lineHeight;
                Rect(new Vector2(_size.X / 2f, y - 4f), new Vector2(_size.X - PAD * 2f, 2f), T.Line);
                Text(text, new Vector2(_size.X / 2f, y), T.Label, TextAlignment.CENTER);
            }

            void Text(string text, Vector2 pos, Color color, TextAlignment align)
            {
                _frame.Add(new MySprite(SpriteType.TEXT, text, pos + _offset, null, color, "Monospace", align, _scale));
            }

            void Rect(Vector2 center, Vector2 size, Color color)
            {
                _frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", center + _offset, size, color));
            }
        }
    }
}
