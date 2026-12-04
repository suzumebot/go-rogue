using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GoCommon.Fx
{
    /// <summary>uGUI の部品をコードで作るための小さな道具集。</summary>
    public static class UiKit
    {
        private static Sprite _circle;
        private static Sprite _ring;
        private static Sprite _spark;
        private static Sprite _vignette;
        private static Sprite _softGlow;
        private static Sprite _stoneBlack;
        private static Sprite _stoneWhite;
        private static Sprite _boardWood;

        /// <summary>黒の碁石（左上から光が当たる、つやのある石。右下に薄い影）。色は付けずに白のまま使う。</summary>
        public static Sprite StoneBlack
        {
            get
            {
                if (_stoneBlack == null)
                {
                    _stoneBlack = CreateStoneSprite(160, false);
                }

                return _stoneBlack;
            }
        }

        /// <summary>白の碁石（はまぐり碁石のような、うっすらした縞）。</summary>
        public static Sprite StoneWhite
        {
            get
            {
                if (_stoneWhite == null)
                {
                    _stoneWhite = CreateStoneSprite(160, true);
                }

                return _stoneWhite;
            }
        }

        /// <summary>碁盤の木目（榧のような明るい木の柾目）。</summary>
        public static Sprite BoardWood
        {
            get
            {
                if (_boardWood == null)
                {
                    _boardWood = CreateWoodSprite(512);
                }

                return _boardWood;
            }
        }

        /// <summary>石の画像の中で、石そのものが占める大きさ（残りは影の分）。表示の大きさを決める時に使う。</summary>
        public const float StoneFill = 0.92f;

        /// <summary>光の粒（4方向に光る星）のスプライト。色は Image.color で付ける。</summary>
        public static Sprite Spark
        {
            get
            {
                if (_spark == null)
                {
                    _spark = CreateSparkSprite(64);
                }

                return _spark;
            }
        }

        /// <summary>画面のふちだけが白く、中央が透明なスプライト（画面のふちを光らせる演出用）。</summary>
        /// <summary>中心が明るく、ふちに向かって消えていく丸い光のスプライト（後光など）。色は Image.color で付ける。</summary>
        public static Sprite SoftGlow
        {
            get
            {
                if (_softGlow == null)
                {
                    _softGlow = CreateSoftGlowSprite(128);
                }

                return _softGlow;
            }
        }

        public static Sprite Vignette
        {
            get
            {
                if (_vignette == null)
                {
                    _vignette = CreateVignetteSprite(128);
                }

                return _vignette;
            }
        }

        /// <summary>白い円のスプライト（石の表示用。色は Image.color で付ける）。</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    _circle = CreateCircleSprite(128);
                }

                return _circle;
            }
        }

        /// <summary>白いリング（輪）のスプライト（ナビのマーク用）。</summary>
        private static Sprite _roundFrame;

        /// <summary>
        /// 輪と同じ太さの線で、四隅が丸い四角の枠を描くためのスプライト（Image.type を Sliced にして使う）。
        /// 輪の絵を9分割し、角は輪の四分円、辺はまっすぐな線になる。
        /// </summary>
        public static Sprite RoundFrame
        {
            get
            {
                if (_roundFrame == null)
                {
                    _roundFrame = CreateRingSprite(128, 0.16f, 63f);
                }

                return _roundFrame;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (_ring == null)
                {
                    _ring = CreateRingSprite(128, 0.16f);
                }

                return _ring;
            }
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>anchor を基準に、中心の位置と大きさを指定して置く。</summary>
        public static void Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        /// <summary>親いっぱいに広げる。</summary>
        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var rt = CreateRect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var rt = CreateRect(name, parent);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>
        /// ボタンを作る。sound は押した時に鳴らす効果音の名前（null なら鳴らさない）。
        /// その音のファイルがまだなければ、共通のボタンの音（se_button）を鳴らす。
        /// </summary>
        public static Button CreateButton(string name, Transform parent, string label, float fontSize, UnityAction onClick, string sound = null)
        {
            var image = CreateImage(name, parent, Palette.ButtonFace);
            image.raycastTarget = true;
            Glow(image, Palette.NeonCyan, 3f);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f);
            button.colors = colors;
            if (sound != null)
            {
                button.onClick.AddListener(() => Sound.PlayOr(sound, "se_button"));
            }
            if (onClick != null)
            {
                button.onClick.AddListener(onClick);
            }

            var text = CreateText("Label", image.transform, label, fontSize, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>横向きのスライダー（0〜1）。width は長さ。値が変わると onChange を呼ぶ。</summary>
        public static Slider CreateSlider(string name, Transform parent, float width, float value, UnityAction<float> onChange)
        {
            var background = CreateImage(name, parent, Palette.ButtonFace);
            background.raycastTarget = true;
            background.rectTransform.sizeDelta = new Vector2(width, 18f);
            Glow(background, Palette.NeonCyan, 2f);

            var fillArea = CreateRect("FillArea", background.transform);
            Stretch(fillArea);
            var fill = CreateImage("Fill", fillArea, Palette.NeonCyan);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = CreateRect("HandleArea", background.transform);
            Stretch(handleArea);
            handleArea.offsetMin = new Vector2(16f, 0f);
            handleArea.offsetMax = new Vector2(-16f, 0f);
            var handle = CreateImage("Handle", handleArea, Color.white, Circle);
            handle.raycastTarget = true;
            handle.rectTransform.sizeDelta = new Vector2(36f, 18f);

            var slider = background.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            if (onChange != null)
            {
                slider.onValueChanged.AddListener(onChange);
            }

            return slider;
        }

        /// <summary>輪郭を付けて、ネオンが光っているように見せる。</summary>
        public static Outline Glow(Graphic graphic, Color color, float distance)
        {
            var outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            return outline;
        }

        private static Sprite CreateStoneSprite(int size, bool white)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = white ? "StoneWhite" : "StoneBlack",
            };

            var pixels = new Color32[size * size];
            float center = size * 0.5f;
            float radius = size * StoneFill * 0.5f;
            var light = new Vector3(-0.45f, 0.55f, 0.7f).normalized; // 左上から
            var half = (light + Vector3.forward).normalized;
            var shadowCenter = new Vector2(center + size * 0.03f, center - size * 0.035f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;

                    // 影（石の右下に、ぼんやり）
                    float sd = Vector2.Distance(new Vector2(px, py), shadowCenter) / radius;
                    float shadow = Mathf.Clamp01((1.06f - sd) / 0.12f) * 0.35f;
                    var color = new Color(0f, 0f, 0f, shadow);

                    float dx = (px - center) / radius;
                    float dy = (py - center) / radius;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < 1f)
                    {
                        // 少しつぶれた丸みの面（碁石は平たい）
                        float z = Mathf.Sqrt(1f - d2) * 0.6f;
                        var normal = new Vector3(dx, dy, z).normalized;
                        float diffuse = Mathf.Max(0f, Vector3.Dot(normal, light));
                        float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(normal, half)), white ? 18f : 40f);
                        float v;
                        if (white)
                        {
                            // はまぐりの縞: 中心から少しずれた点からの距離で、うっすら明暗
                            float ring = Mathf.Sin(Mathf.Sqrt((dx + 0.9f) * (dx + 0.9f) + (dy + 0.3f) * (dy + 0.3f)) * 32f);
                            v = 0.80f + diffuse * 0.17f + ring * 0.012f + spec * 0.12f;
                        }
                        else
                        {
                            v = 0.05f + diffuse * 0.13f + spec * 0.55f;
                        }

                        v = Mathf.Clamp01(v);
                        var stone = white ? new Color(v, v, v * 0.97f, 1f) : new Color(v, v, v * 1.05f, 1f);

                        // ふちのなめらかさ
                        float edge = Mathf.Clamp01((1f - Mathf.Sqrt(d2)) * radius);
                        color = Color.Lerp(color, stone, edge);
                        color.a = Mathf.Max(shadow, edge);
                    }

                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateWoodSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "BoardWood",
            };

            var pixels = new Color32[size * size];
            var lightWood = new Color(0.90f, 0.73f, 0.45f);
            var darkWood = new Color(0.74f, 0.53f, 0.28f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 縦にまっすぐ通る木目（柾目）。ゆらぎを少し加える
                    float wobble = Mathf.PerlinNoise(x * 0.01f, y * 0.003f) * 9f;
                    float grain = 0.5f + 0.5f * Mathf.Sin(x * 0.11f + wobble);
                    grain = grain * grain * grain;
                    float fine = Mathf.PerlinNoise(x * 0.35f, y * 0.02f);
                    float broad = Mathf.PerlinNoise(x * 0.004f + 10f, y * 0.004f + 10f);
                    float t = Mathf.Clamp01(grain * 0.35f + fine * 0.15f + broad * 0.25f);
                    pixels[y * size + x] = Color.Lerp(lightWood, darkWood, t);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSparkSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "Spark",
            };

            var pixels = new Color32[size * size];
            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - center) / center;
                    float dy = Mathf.Abs(y + 0.5f - center) / center;
                    // 中心の丸い光と、縦横に伸びる細い光
                    float core = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2.2f);
                    float cross = Mathf.Clamp01(1f - dx * 8f) * Mathf.Clamp01(1f - dy) + Mathf.Clamp01(1f - dy * 8f) * Mathf.Clamp01(1f - dx);
                    float alpha = Mathf.Clamp01(core + cross * 0.8f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSoftGlowSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "SoftGlow",
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f;
                    float dy = (y + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float alpha = Mathf.Clamp01(1f - r);
                    alpha *= alpha;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateVignetteSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "Vignette",
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // ふちからの近さ（0: 中央、1: ふち）
                    float u = Mathf.Abs((x + 0.5f) / size - 0.5f) * 2f;
                    float v = Mathf.Abs((y + 0.5f) / size - 0.5f) * 2f;
                    float edge = Mathf.Max(u, v);
                    float alpha = Mathf.Clamp01((edge - 0.6f) / 0.4f);
                    alpha *= alpha;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRingSprite(int size, float thickness, float border = 0f)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "Ring",
            };

            var pixels = new Color32[size * size];
            float radius = size * 0.5f;
            float inner = radius - size * thickness;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance) * Mathf.Clamp01(distance - inner);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "Circle",
            };

            var pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - radius;
                    float dy = y + 0.5f - radius;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
