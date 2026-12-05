using UnityEngine;

namespace Game.MainMenu
{
    /// <summary>
    /// Ana menüdeki at / tay etkileşimi için kodla üretilen keçe görünümlü sprite'lar (kalp, dil) ve kısa sesler
    /// (dil çıkarma "blep", dudak titretme "pırrr", konma "tup", zıplama "boing"). Hepsi ilk istekte bir kez üretilir.
    /// </summary>
    public static class MenuPetFx
    {
        private static Sprite _heart;
        private static Sprite _tongue;
        private static AudioClip _blep;
        private static AudioClip _raspberry;
        private static AudioClip _thump;
        private static AudioClip _boing;

        private const int Rate = 44100;

        // ------------------------------------------------------------------
        // Sprite'lar
        // ------------------------------------------------------------------

        /// <summary>Keçe kalp: kırmızı-pembe dolgu, koyu kenar bandı, hafif keçe dokusu. 1 x 1 birim, pivot ortada.</summary>
        public static Sprite Heart
        {
            get
            {
                if (_heart != null) return _heart;
                const int size = 96;
                Color fill = new Color(0.90f, 0.26f, 0.34f, 1f);
                Color rim = new Color(0.62f, 0.12f, 0.20f, 1f);
                Texture2D tex = NewTexture(size, size, "MenuHeart");
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // 3x3 alt örnekleme: yumuşak kenar
                        float cover = 0f;
                        float inner = 0f;
                        for (int sy = 0; sy < 3; sy++)
                        {
                            for (int sx = 0; sx < 3; sx++)
                            {
                                float u = (x + (sx + 0.5f) / 3f) / size;
                                float v = (y + (sy + 0.5f) / 3f) / size;
                                float hx = (u - 0.5f) * 2.7f;
                                float hy = (v - 0.47f) * 2.7f;
                                if (InHeart(hx, hy)) cover += 1f / 9f;
                                if (InHeart(hx * 1.16f, hy * 1.16f + 0.03f)) inner += 1f / 9f;
                            }
                        }
                        float grain = Grain(x, y) * 0.08f;
                        Color c = Color.Lerp(rim, fill, inner);
                        c = new Color(c.r + grain, c.g + grain * 0.6f, c.b + grain * 0.6f, cover);
                        px[y * size + x] = c;
                    }
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                _heart = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                _heart.name = "MenuHeart";
                return _heart;
            }
        }

        /// <summary>
        /// Keçe dil: sola doğru yuvarlak uçlu, ortasında koyu bir çizgi (dil yarığı). 1 x 0.5 birim,
        /// pivot sağ kenarın ortası (ağız): x ölçeği büyüdükçe dil sola, başın baktığı yöne uzar.
        /// </summary>
        public static Sprite Tongue
        {
            get
            {
                if (_tongue != null) return _tongue;
                const int w = 128;
                const int h = 64;
                Color fill = new Color(0.95f, 0.50f, 0.58f, 1f);
                Color dark = new Color(0.78f, 0.30f, 0.40f, 1f);
                Texture2D tex = NewTexture(w, h, "MenuTongue");
                Color[] px = new Color[w * h];
                float r = h * 0.5f - 2f;
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        float cover = 0f;
                        for (int sy = 0; sy < 3; sy++)
                        {
                            for (int sx = 0; sx < 3; sx++)
                            {
                                float fx = x + (sx + 0.5f) / 3f;
                                float fy = y + (sy + 0.5f) / 3f;
                                // Sol uç yarım daire, gövde dikdörtgen; sağ kenar ağızda (düz).
                                float cy = h * 0.5f;
                                bool inside;
                                if (fx < r + 2f)
                                {
                                    float dx = fx - (r + 2f);
                                    float dy = fy - cy;
                                    inside = dx * dx + dy * dy <= r * r;
                                }
                                else
                                {
                                    inside = Mathf.Abs(fy - cy) <= r * (1f - 0.12f * (fx / w));
                                }
                                if (inside) cover += 1f / 9f;
                            }
                        }
                        float groove = Mathf.Clamp01(1f - Mathf.Abs(y - h * 0.5f) / 2.2f) * Mathf.Clamp01((x - 18f) / 30f);
                        float rimDist = Mathf.Abs(y - h * 0.5f) / r;
                        Color c = Color.Lerp(fill, dark, Mathf.Max(groove * 0.8f, Mathf.Clamp01((rimDist - 0.78f) * 4f) * 0.55f));
                        float grain = Grain(x, y) * 0.07f;
                        px[y * w + x] = new Color(c.r + grain, c.g + grain * 0.6f, c.b + grain * 0.6f, cover);
                    }
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                _tongue = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(1f, 0.5f), w);
                _tongue.name = "MenuTongue";
                return _tongue;
            }
        }

        private static Texture2D NewTexture(int w, int h, string name)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        /// <summary>Klasik kalp eğrisi: (x² + y² − 1)³ − x²·y³ ≤ 0 (y yukarı).</summary>
        private static bool InHeart(float x, float y)
        {
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y <= 0f;
        }

        /// <summary>Keçe dokusu için sabit, hafif piksel gürültüsü (−1..1).</summary>
        private static float Grain(int x, int y)
        {
            float n = Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.5453f;
            n -= Mathf.Floor(n);
            float m = Mathf.PerlinNoise(x * 0.21f, y * 0.21f);
            return (n - 0.5f) * 0.9f + (m - 0.5f) * 1.1f;
        }

        // ------------------------------------------------------------------
        // Sesler
        // ------------------------------------------------------------------

        /// <summary>Dil çıkarma: kısa, aşağı kayan "blep".</summary>
        public static AudioClip Blep
        {
            get
            {
                if (_blep != null) return _blep;
                int n = (int)(Rate * 0.12f);
                float[] d = new float[n];
                float phase = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    float f = Mathf.Lerp(560f, 210f, Mathf.Pow(t, 0.7f));
                    phase += f / Rate * Mathf.PI * 2f;
                    float env = Mathf.Min(1f, i / (Rate * 0.004f)) * Mathf.Exp(-t * 5.5f);
                    d[i] = (Mathf.Sin(phase) * 0.8f + Mathf.Sin(phase * 2f) * 0.2f) * env * 0.8f;
                }
                _blep = Clip("menu_blep", d);
                return _blep;
            }
        }

        /// <summary>Dudak titretme / dil çıkarıp "pırrr": vızıltılı, dalgalanan, alçak geçiren süzgeçli ses.</summary>
        public static AudioClip Raspberry
        {
            get
            {
                if (_raspberry != null) return _raspberry;
                int n = (int)(Rate * 0.55f);
                float[] d = new float[n];
                System.Random rng = new System.Random(7);
                float lp = 0f;
                float phase = 0f;
                for (int i = 0; i < n; i++)
                {
                    float time = (float)i / Rate;
                    float t = (float)i / n;
                    float f = 95f + Mathf.Sin(time * 9f) * 12f;
                    phase += f / Rate;
                    float saw = (phase - Mathf.Floor(phase)) * 2f - 1f;
                    float flap = 0.55f + 0.45f * Mathf.Sign(Mathf.Sin(time * Mathf.PI * 2f * 27f));
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    float raw = (saw * 0.7f + noise * 0.45f) * flap;
                    lp += (raw - lp) * 0.18f;
                    float env = Mathf.Min(1f, t / 0.05f) * Mathf.Min(1f, (1f - t) / 0.22f);
                    d[i] = lp * env * 0.9f;
                }
                _raspberry = Clip("menu_raspberry", d);
                return _raspberry;
            }
        }

        /// <summary>Toynakların yere konması: kısa, boğuk "tup".</summary>
        public static AudioClip Thump
        {
            get
            {
                if (_thump != null) return _thump;
                int n = (int)(Rate * 0.2f);
                float[] d = new float[n];
                System.Random rng = new System.Random(11);
                float lp = 0f;
                float phase = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = (float)i / n;
                    float f = Mathf.Lerp(110f, 48f, t);
                    phase += f / Rate * Mathf.PI * 2f;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.08f;
                    float env = Mathf.Exp(-t * 9f);
                    d[i] = (Mathf.Sin(phase) * 0.85f + lp * 0.9f * Mathf.Exp(-t * 25f)) * env;
                }
                _thump = Clip("menu_thump", d);
                return _thump;
            }
        }

        /// <summary>Zıplama: yukarı kayan, hafif titrek, yumuşak "boing".</summary>
        public static AudioClip Boing
        {
            get
            {
                if (_boing != null) return _boing;
                int n = (int)(Rate * 0.3f);
                float[] d = new float[n];
                float phase = 0f;
                for (int i = 0; i < n; i++)
                {
                    float time = (float)i / Rate;
                    float t = (float)i / n;
                    float f = Mathf.Lerp(240f, 520f, Mathf.Sqrt(t)) * (1f + Mathf.Sin(time * Mathf.PI * 2f * 18f) * 0.06f * (1f - t));
                    phase += f / Rate * Mathf.PI * 2f;
                    float env = Mathf.Min(1f, i / (Rate * 0.01f)) * Mathf.Exp(-t * 3.6f);
                    d[i] = Mathf.Sin(phase) * env * 0.55f;
                }
                _boing = Clip("menu_boing", d);
                return _boing;
            }
        }

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }
    }
}
