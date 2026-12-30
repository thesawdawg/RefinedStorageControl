using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>Which end of a text its position names.</summary>
    internal enum TextAlign { Left, Center, Right }

    /// <summary>
    /// Draws text, boxes and item icons on a screen in the world. A single screen is 100 units wide, and y goes down from
    /// its top. A picture across several screens is drawn larger and has a size of its own. Everything ends up in three meshes, however much is on the screen. The model brings the font and materials.
    /// </summary>
    internal sealed class ScreenPainter
    {
        /// <summary>The size of a single screen.</summary>
        public const float PanelWidth = 100, PanelHeight = 92.5f;
        /// <summary>From one screen to the next, in units of a single screen: a block is one metre, and the glass a bit less.</summary>
        private const float Pitch = 107.3f;
        /// <summary>How far a large picture stands in front of the glass, to cover the frames between its screens.</summary>
        private const float Lift = 2.2f;
        private const int GlyphPixels = 64;
        private static readonly Color Glass = new Color(0.04f, 0.047f, 0.055f);
        private const string Ellipsis = "…";

        /// <summary>One of the three layers of a screen.</summary>
        private sealed class Layer
        {
            public readonly Mesh Mesh = new Mesh { name = "RscScreen" };
            public readonly MeshRenderer Renderer;
            private readonly Transform _part;
            private readonly List<Vector3> _points = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<Color> _colors = new List<Color>();
            // Triangles by texture. Only icons use more than one.
            private readonly Dictionary<Texture, List<int>> _faces = new Dictionary<Texture, List<int>>();

            public Layer(Transform screen, string name)
            {
                _part = screen.Find(name);
                Renderer = _part.GetComponent<MeshRenderer>();
                _part.GetComponent<MeshFilter>().sharedMesh = Mesh;
                // The game hides groups of blocks that are out of sight. A large picture can be in sight when the block
                // that draws it is not.
                _part.tag = "NoOcclude";
            }

            /// <summary>Sets how large everything is drawn and how far in front of the glass.</summary>
            public void Fit(float scale, float lift)
            {
                _part.localScale = new Vector3(scale, scale, 1);
                _part.localPosition = new Vector3(0, 0, -lift);
            }

            /// <summary>Adds a four-cornered shape, clockwise from its top left corner as the viewer sees it.</summary>
            public void Quad(Texture texture, Vector2[] corners, Vector2[] uvs, Color color)
            {
                int first = _points.Count;
                for (int i = 0; i < 4; i++)
                {
                    _points.Add(new Vector3(corners[i].x, -corners[i].y, 0));
                    _uvs.Add(uvs[i]);
                    _colors.Add(color);
                }
                if (!_faces.TryGetValue(texture, out var faces))
                    _faces[texture] = faces = new List<int>();
                faces.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            /// <summary>Shows what was added and starts over.</summary>
            public IReadOnlyCollection<Texture> Upload()
            {
                Mesh.Clear();
                Mesh.SetVertices(_points);
                Mesh.SetUVs(0, _uvs);
                Mesh.SetColors(_colors);
                Mesh.subMeshCount = _faces.Count;
                var textures = _faces.Keys.ToList();
                for (int i = 0; i < textures.Count; i++)
                    Mesh.SetTriangles(_faces[textures[i]], i);
                _points.Clear(); _uvs.Clear(); _colors.Clear(); _faces.Clear();
                return textures;
            }
        }

        private struct Label
        {
            public string Text;
            public float X, Y, Size, MaxWidth;
            public Color Color;
            public TextAlign Align;
        }

        private static readonly Vector2[] FullImage = { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
        private static readonly Dictionary<(Material, Texture), Material> Materials = new Dictionary<(Material, Texture), Material>();
        private readonly Layer _fill, _icons, _text;
        private readonly Material _fillMaterial, _iconMaterial, _textMaterial;
        private readonly List<Label> _labels = new List<Label>();
        private readonly Font _font;

        private bool _large;

        /// <summary>Size of the picture in units.</summary>
        public float Width { get; private set; } = PanelWidth;
        public float Height { get; private set; } = PanelHeight;

        /// <summary>All text on the screen, for tests.</summary>
        public string Written { get; private set; } = "";

        /// <summary>The font, whose image the game can lay out anew at any time. The screen must then be drawn again.</summary>
        public Font Font => _font;

        /// <summary>Takes over the screen of a monitor's model.</summary>
        /// <param name="screen">The part named Screen, made by the Unity builder.</param>
        public ScreenPainter(Transform screen)
        {
            _fill = new Layer(screen, "Fill");
            _icons = new Layer(screen, "Icons");
            _text = new Layer(screen, "Text");
            _fillMaterial = _fill.Renderer.sharedMaterial;
            _iconMaterial = _icons.Renderer.sharedMaterial;
            _textMaterial = _text.Renderer.sharedMaterial;
            _font = screen.GetComponentInChildren<TextMesh>(true).font;
        }

        /// <summary>Frees the meshes.</summary>
        public void Destroy()
        {
            foreach (var layer in new[] { _fill, _icons, _text })
                UnityEngine.Object.Destroy(layer.Mesh);
        }

        /// <summary>Forgets materials whose images belong to a world that is closing.</summary>
        public static void Reset()
        {
            foreach (var material in Materials.Values)
                UnityEngine.Object.Destroy(material);
            Materials.Clear();
        }

        /// <summary>Forgets an image that is about to be freed.</summary>
        public static void Forget(Texture texture)
        {
            foreach (var key in Materials.Keys.Where(k => k.Item2 == texture).ToList())
            {
                UnityEngine.Object.Destroy(Materials[key]);
                Materials.Remove(key);
            }
        }

        /// <summary>Spreads the picture over a rectangle of screens, of which this is the top left one.</summary>
        /// <param name="columns">Screens side by side.</param>
        /// <param name="rows">Screens above each other.</param>
        public void Spread(int columns, int rows)
        {
            float wide = (columns - 1) * Pitch + PanelWidth, tall = (rows - 1) * Pitch + PanelHeight;
            // Never less room than on a single screen, so every page still fits.
            float scale = Mathf.Min(wide / PanelWidth, tall / PanelHeight);
            Width = wide / scale;
            Height = tall / scale;
            _large = columns * rows > 1;
            foreach (var layer in new[] { _fill, _icons, _text })
                layer.Fit(scale, _large ? Lift : 0);
        }

        /// <summary>Starts a picture.</summary>
        public void Begin()
        {
            if (_large)
                Box(0, 0, Width, Height, Glass);
        }

        /// <summary>Draws a filled box.</summary>
        public void Box(float x, float y, float width, float height, Color color) =>
            Shape(new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height), new Vector2(x, y + height), color);

        /// <summary>Draws a filled shape with four corners, clockwise from the top left.</summary>
        public void Shape(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color) =>
            _fill.Quad(Texture2D.whiteTexture, new[] { a, b, c, d }, FullImage, color);

        /// <summary>
        /// Returns a colour as it would look when it covers only part of the dark glass. The game blends in linear light,
        /// where a faint see-through colour comes out bright.
        /// </summary>
        /// <param name="strength">0 for the glass alone, 1 for the full colour.</param>
        public static Color Dim(Color color, float strength) => Color.Lerp(Glass, color, strength);

        /// <summary>Draws a level: a dark track, filled from the left.</summary>
        /// <param name="part">How much is filled, 0 to 1.</param>
        public void Level(float x, float y, float width, float height, float part, Color color)
        {
            Box(x, y, width, height, Dim(color, 0.16f));
            Box(x, y, width * Mathf.Clamp01(part), height, color);
        }

        /// <summary>Writes a line of text.</summary>
        /// <param name="y">Middle of the capital letters.</param>
        /// <param name="size">Height of a line.</param>
        /// <param name="maxWidth">Longer text is cut and ends with dots.</param>
        public void Text(string text, float x, float y, float size, Color color, TextAlign align = TextAlign.Left, float maxWidth = float.MaxValue) =>
            _labels.Add(new Label { Text = text, X = x, Y = y, Size = size, Color = color, Align = align, MaxWidth = maxWidth });

        /// <summary>Returns how wide a line of text will be.</summary>
        public float Measure(string text, float size)
        {
            _font.RequestCharactersInTexture(text, GlyphPixels);
            return WidthOf(text, size);
        }

        /// <summary>Draws the icon that an item has in the inventory. Does nothing if the game has none.</summary>
        public void Icon(ItemClass item, float x, float y, float size)
        {
            string name = item.GetIconName();
            var atlas = LocalPlayerUI.GetUIForPrimaryPlayer()?.xui?.GetAtlasByName("ItemIconAtlas", name);
            var sprite = atlas?.GetSprite(name);
            var image = atlas?.texture;
            if (sprite == null || image == null)
                return;
            float left = sprite.x / (float)image.width, right = (sprite.x + sprite.width) / (float)image.width;
            // Sprites are measured from the top of the image, and texture coordinates from the bottom.
            float top = 1 - sprite.y / (float)image.height, bottom = 1 - (sprite.y + sprite.height) / (float)image.height;
            float scale = size / Mathf.Max(sprite.width, sprite.height), wide = sprite.width * scale, tall = sprite.height * scale;
            x += (size - wide) / 2;
            y += (size - tall) / 2;
            _icons.Quad(image, new[] { new Vector2(x, y), new Vector2(x + wide, y), new Vector2(x + wide, y + tall), new Vector2(x, y + tall) },
                new[] { new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom) }, item.GetIconTint());
        }

        /// <summary>Draws a picture. It fills the space, so what does not fit at the sides or at the top and bottom is left out.</summary>
        /// <param name="strength">1 as it is; less makes it darker.</param>
        public void Picture(RenderTexture image, float x, float y, float width, float height, float strength = 1)
        {
            float shape = width / height * image.height / image.width;
            float wide = Mathf.Min(1, shape) / 2, tall = Mathf.Min(1, 1 / shape) / 2;
            _icons.Quad(image, new[] { new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height), new Vector2(x, y + height) },
                new[] { new Vector2(0.5f - wide, 0.5f + tall), new Vector2(0.5f + wide, 0.5f + tall), new Vector2(0.5f + wide, 0.5f - tall),
                    new Vector2(0.5f - wide, 0.5f - tall) }, new Color(strength, strength, strength));
        }

        /// <summary>Shows what was drawn since the last call.</summary>
        public void Finish()
        {
            // All letters first: asking for a new one can move the others in the font's image.
            var all = new StringBuilder(Ellipsis);
            foreach (var label in _labels)
                all.Append(label.Text);
            _font.RequestCharactersInTexture(all.ToString(), GlyphPixels);
            foreach (var label in _labels)
                Write(label);
            Written = string.Join(" | ", _labels.Select(l => l.Text));
            _labels.Clear();
            Apply(_fill, _fillMaterial);
            Apply(_icons, _iconMaterial);
            Apply(_text, _textMaterial);
        }

        private static void Apply(Layer layer, Material model)
        {
            layer.Renderer.sharedMaterials = layer.Upload().Select(texture => MaterialFor(model, texture)).ToArray();
        }

        private static Material MaterialFor(Material model, Texture texture)
        {
            if (!Materials.TryGetValue((model, texture), out var material) || material == null)
            {
                Materials[(model, texture)] = material = new Material(model) { mainTexture = texture };
                // What the game draws has no meaning in alpha, where other images say what is see-through.
                material.SetFloat("_Opaque", texture is RenderTexture ? 1 : 0);
            }
            return material;
        }

        private float WidthOf(string text, float size)
        {
            float width = 0;
            foreach (char c in text)
                if (_font.GetCharacterInfo(c, out var glyph, GlyphPixels))
                    width += glyph.advance;
            return width * size / GlyphPixels;
        }

        private string Fit(string text, float size, float maxWidth)
        {
            if (WidthOf(text, size) <= maxWidth)
                return text;
            int length = text.Length - 1;
            while (length > 0 && WidthOf(text.Substring(0, length).TrimEnd() + Ellipsis, size) > maxWidth)
                length--;
            return text.Substring(0, length).TrimEnd() + Ellipsis;
        }

        private void Write(Label label)
        {
            string text = Fit(label.Text, label.Size, label.MaxWidth);
            float scale = label.Size / GlyphPixels, x = label.X;
            if (label.Align != TextAlign.Left)
                x -= WidthOf(text, label.Size) * (label.Align == TextAlign.Center ? 0.5f : 1);
            // Letters stand on the base line; capitals are about 0.65 of the size in height.
            float line = label.Y + label.Size * 0.325f;
            foreach (char c in text)
            {
                if (!_font.GetCharacterInfo(c, out var glyph, GlyphPixels))
                    continue;
                float left = x + glyph.minX * scale, right = x + glyph.maxX * scale, top = line - glyph.maxY * scale, bottom = line - glyph.minY * scale;
                _text.Quad(_font.material.mainTexture,
                    new[] { new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom) },
                    new[] { glyph.uvTopLeft, glyph.uvTopRight, glyph.uvBottomRight, glyph.uvBottomLeft }, label.Color);
                x += glyph.advance * scale;
            }
        }
    }
}
