using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Code2Create.UnitySandbox.LocalDemo
{
    // ローカルな材質の並び。正式catalogのIDへはResolveMaterialで対応づける。
    internal enum DemoMaterial
    {
        Gold = 0,
        Iron = 1,
        Lantern = 2,
        Glass = 3,
        Diamond = 4,
        Grass = 5,
        Dirt = 6,
        Stone = 7,
        Tnt = 8,
        Unknown = 9
    }

    internal sealed class DemoPalette : System.IDisposable
    {
        private readonly List<Object> owned = new List<Object>();
        private readonly Material[] materials = new Material[10];
        private readonly Dictionary<string, Material> blockMaterials = new Dictionary<string, Material>(System.StringComparer.Ordinal);

        internal Material GrassTop { get; }
        internal Material SnowyGrassTop { get; }
        internal Material UnstableTnt { get; }
        internal Material Guide { get; }
        internal Material GuideDotted { get; }
        internal Material Highlight { get; }

        internal DemoPalette()
        {
            var shader = Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("Standard shaderが必要です。Built-in Render Pipelineで開いてください。");

            var border = BorderTexture();
            var glowstoneTex = GlowstoneBorderTexture();
            var stainedGlassTex = CreateGlassFrameTexture(interiorAlpha: 0.38f, borderAlpha: 0.86f);
            var clearGlassTex = CreateGlassFrameTexture(interiorAlpha: 0.28f, borderAlpha: 0.78f);
            var tintedGlassTex = CreateGlassFrameTexture(interiorAlpha: 0.80f, borderAlpha: 0.94f);
            var gelCoreTex = CreateCoreGelTexture();
            var woolTex = WoolWeaveTexture();
            var shroomTex = ShroomlightTexture();
            var tntTex = TntTexture();

            // 基本10ブロック（air除く9種 + Unknown）を構築・登録（草側面・土の低光沢維持）
            var gold = CreateStandardMaterial(shader, "Demo Gold", new Color(1f, .72f, .17f), border, metallic: .55f, glossiness: .45f);
            var iron = CreateStandardMaterial(shader, "Demo Iron", new Color(.78f, .83f, .88f), border, metallic: .55f, glossiness: .45f);
            var lantern = CreateStandardMaterial(shader, "Demo Lantern", new Color(.74f, .89f, .85f), border, metallic: .05f, glossiness: .22f, emissionScale: .10f);
            var glass = CreateStandardMaterial(shader, "Demo Glass", new Color(.62f, .88f, 1f), clearGlassTex, metallic: .05f, glossiness: .86f, transparent: true);
            var diamond = CreateStandardMaterial(shader, "Demo Diamond", new Color(.08f, .58f, .98f), border, metallic: .05f, glossiness: .22f);
            var grass = CreateStandardMaterial(shader, "Demo Grass", new Color(.42f, .27f, .13f), null, metallic: 0f, glossiness: .03f);
            var dirt = CreateStandardMaterial(shader, "Demo Dirt", new Color(.45f, .29f, .15f), null, metallic: 0f, glossiness: .03f);
            var stone = CreateStandardMaterial(shader, "Demo Stone", new Color(.52f, .54f, .57f), null, metallic: .05f, glossiness: .22f);
            var tnt = CreateStandardMaterial(shader, "Demo Tnt", Color.white, tntTex, metallic: .05f, glossiness: .22f);
            var unknown = CreateStandardMaterial(shader, "Demo Unknown", new Color(.74f, .46f, .85f), border, metallic: .05f, glossiness: .22f);

            materials[(int)DemoMaterial.Gold] = gold;
            materials[(int)DemoMaterial.Iron] = iron;
            materials[(int)DemoMaterial.Lantern] = lantern;
            materials[(int)DemoMaterial.Glass] = glass;
            materials[(int)DemoMaterial.Diamond] = diamond;
            materials[(int)DemoMaterial.Grass] = grass;
            materials[(int)DemoMaterial.Dirt] = dirt;
            materials[(int)DemoMaterial.Stone] = stone;
            materials[(int)DemoMaterial.Tnt] = tnt;
            materials[(int)DemoMaterial.Unknown] = unknown;

            RegisterBlock("minecraft:gold_block", gold);
            RegisterBlock("minecraft:iron_block", iron);
            RegisterBlock("minecraft:sea_lantern", lantern);
            RegisterBlock("minecraft:glass", glass);
            RegisterBlock("minecraft:diamond_block", diamond);
            RegisterBlock("minecraft:grass_block", grass);
            RegisterBlock("minecraft:dirt", dirt);
            RegisterBlock("minecraft:stone", stone);
            RegisterBlock("minecraft:tnt", tnt);

            GrassTop = Own(new Material(shader) { name = "Demo grass top", color = new Color(.29f, .53f, .18f) });
            GrassTop.SetFloat("_Metallic", 0f);
            GrassTop.SetFloat("_Glossiness", 0f);
            GrassTop.SetFloat("_SpecularHighlights", 0f);
            GrassTop.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

            SnowyGrassTop = Own(new Material(shader) { name = "Demo snowy grass top", color = new Color(.92f, .96f, 1f) });
            SnowyGrassTop.SetFloat("_Metallic", 0f);
            SnowyGrassTop.SetFloat("_Glossiness", 0.08f);

            UnstableTnt = CreateStandardMaterial(shader, "Demo unstable tnt", new Color(1f, .88f, .82f), tntTex, metallic: .05f, glossiness: .22f);
            UnstableTnt.EnableKeyword("_EMISSION");
            UnstableTnt.SetColor("_EmissionColor", new Color(.35f, .06f, .02f));

            // 16色染料パレット（コンクリート・ウール・テラコッタ・色付きガラス）
            RegisterDyeSeries(shader, woolTex, stainedGlassTex);

            // 無印テラコッタ・遮光ガラス・氷3種・半透明ジェル2種
            RegisterBlock("minecraft:terracotta",
                CreateStandardMaterial(shader, "Demo terracotta", FromHex(0x98, 0x5E, 0x43), null, metallic: 0f, glossiness: .18f));
            RegisterBlock("minecraft:tinted_glass",
                CreateStandardMaterial(shader, "Demo tinted_glass", new Color(.20f, .16f, .24f), tintedGlassTex, metallic: 0f, glossiness: .72f, transparent: true));
            RegisterBlock("minecraft:ice",
                CreateStandardMaterial(shader, "Demo ice", new Color(.56f, .77f, .98f, .55f), null, metallic: 0f, glossiness: .92f, transparent: true));
            RegisterBlock("minecraft:packed_ice",
                CreateStandardMaterial(shader, "Demo packed_ice", new Color(.54f, .71f, .92f), null, metallic: 0f, glossiness: .70f));
            RegisterBlock("minecraft:blue_ice",
                CreateStandardMaterial(shader, "Demo blue_ice", new Color(.40f, .62f, .97f), null, metallic: 0f, glossiness: .86f));
            RegisterBlock("minecraft:slime_block",
                CreateStandardMaterial(shader, "Demo slime_block", FromHex(0x73, 0xC7, 0x54), gelCoreTex, metallic: 0f, glossiness: .78f, transparent: true));
            RegisterBlock("minecraft:honey_block",
                CreateStandardMaterial(shader, "Demo honey_block", FromHex(0xF2, 0x9B, 0x24), gelCoreTex, metallic: 0f, glossiness: .88f, transparent: true));

            // 追加光源5種（枠①: glowstone / froglights、枠なし: shroomlight）
            RegisterBlock("minecraft:glowstone",
                CreateStandardMaterial(shader, "Demo glowstone", new Color(.92f, .72f, .34f), glowstoneTex, metallic: 0f, glossiness: .24f, emissionScale: .15f));
            RegisterBlock("minecraft:shroomlight",
                CreateStandardMaterial(shader, "Demo shroomlight", new Color(.93f, .52f, .26f), shroomTex, metallic: 0f, glossiness: .15f, emissionScale: .16f));
            RegisterBlock("minecraft:ochre_froglight",
                CreateStandardMaterial(shader, "Demo ochre_froglight", new Color(.93f, .85f, .56f), border, metallic: 0f, glossiness: .20f, emissionScale: .14f));
            RegisterBlock("minecraft:verdant_froglight",
                CreateStandardMaterial(shader, "Demo verdant_froglight", new Color(.70f, .89f, .62f), border, metallic: 0f, glossiness: .20f, emissionScale: .14f));
            RegisterBlock("minecraft:pearlescent_froglight",
                CreateStandardMaterial(shader, "Demo pearlescent_froglight", new Color(.89f, .73f, .87f), border, metallic: 0f, glossiness: .20f, emissionScale: .14f));

            Guide = Own(new Material(Shader.Find("Sprites/Default")) { name = "Demo guides" });
            GuideDotted = Own(new Material(Shader.Find("Sprites/Default"))
            {
                name = "Demo dotted guides",
                mainTexture = DottedLineTexture()
            });

            Highlight = CreateStandardMaterial(shader, "Demo highlight", new Color(1f, 0.28f, 0.72f, 0.44f), null, metallic: 0f, glossiness: .22f, transparent: true);
            Highlight.EnableKeyword("_EMISSION");
            Highlight.SetColor("_EmissionColor", new Color(1f, 0.22f, 0.68f) * 0.65f);
        }

        internal Material this[DemoMaterial kind] => materials[(int)kind];

        internal IReadOnlyCollection<string> RegisteredBlockIds => blockMaterials.Keys;

        internal bool HasBlockMaterial(string blockId) =>
            !string.IsNullOrEmpty(blockId) && blockMaterials.ContainsKey(blockId);

        internal static DemoMaterial FromBlockId(string blockId)
        {
            if (string.IsNullOrEmpty(blockId)) return DemoMaterial.Unknown;
            switch (blockId)
            {
                case "minecraft:gold_block": return DemoMaterial.Gold;
                case "minecraft:iron_block": return DemoMaterial.Iron;
                case "minecraft:sea_lantern": return DemoMaterial.Lantern;
                case "minecraft:glass": return DemoMaterial.Glass;
                case "minecraft:diamond_block": return DemoMaterial.Diamond;
                case "minecraft:grass_block": return DemoMaterial.Grass;
                case "minecraft:dirt": return DemoMaterial.Dirt;
                case "minecraft:stone": return DemoMaterial.Stone;
                case "minecraft:tnt": return DemoMaterial.Tnt;
                default: return DemoMaterial.Unknown;
            }
        }

        internal static string BlockIdOf(DemoMaterial kind)
        {
            switch (kind)
            {
                case DemoMaterial.Gold: return "minecraft:gold_block";
                case DemoMaterial.Iron: return "minecraft:iron_block";
                case DemoMaterial.Lantern: return "minecraft:sea_lantern";
                case DemoMaterial.Glass: return "minecraft:glass";
                case DemoMaterial.Diamond: return "minecraft:diamond_block";
                case DemoMaterial.Grass: return "minecraft:grass_block";
                case DemoMaterial.Dirt: return "minecraft:dirt";
                case DemoMaterial.Stone: return "minecraft:stone";
                case DemoMaterial.Tnt: return "minecraft:tnt";
                default: return "minecraft:stone";
            }
        }

        internal Material MaterialFor(string blockId, bool unstable = false)
        {
            if (unstable && string.Equals(blockId, "minecraft:tnt", System.StringComparison.Ordinal))
            {
                return UnstableTnt;
            }
            if (!string.IsNullOrEmpty(blockId) && blockMaterials.TryGetValue(blockId, out var mat))
            {
                return mat;
            }
            return materials[(int)DemoMaterial.Unknown];
        }

        private void RegisterBlock(string blockId, Material material)
        {
            blockMaterials[blockId] = material;
        }

        private Material CreateStandardMaterial(
            Shader shader,
            string name,
            Color color,
            Texture2D mainTexture,
            float metallic,
            float glossiness,
            float emissionScale = 0f,
            bool transparent = false)
        {
            var m = Own(new Material(shader) { name = name, color = color, mainTexture = mainTexture });
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", glossiness);
            if (emissionScale > 0f)
            {
                m.EnableKeyword("_EMISSION");
                if (mainTexture != null)
                {
                    m.SetTexture("_EmissionMap", mainTexture);
                }
                m.SetColor("_EmissionColor", color * emissionScale);
            }
            if (transparent)
            {
                ConfigureTransparent(m);
            }
            return m;
        }

        private void RegisterDyeSeries(Shader shader, Texture2D woolTex, Texture2D stainedGlassTex)
        {
            var entries = new (string Dye, Color Concrete, Color Wool, Color Terracotta, Color Glass)[]
            {
                ("white",      FromHex(0xDC, 0xE1, 0xE2), FromHex(0xE6, 0xE9, 0xE9), FromHex(0xD1, 0xB1, 0xA1), FromHex(0xEB, 0xEF, 0xF2)),
                ("orange",     FromHex(0xE0, 0x61, 0x00), FromHex(0xF0, 0x76, 0x13), FromHex(0xA1, 0x53, 0x25), FromHex(0xE8, 0x7A, 0x24)),
                ("magenta",    FromHex(0xA9, 0x30, 0x9F), FromHex(0xBD, 0x44, 0xB3), FromHex(0x95, 0x58, 0x6C), FromHex(0xBF, 0x4D, 0xBE)),
                ("light_blue", FromHex(0x24, 0x89, 0xC7), FromHex(0x3A, 0xAF, 0xD9), FromHex(0x71, 0x6C, 0x89), FromHex(0x4F, 0xA9, 0xDF)),
                ("yellow",     FromHex(0xF1, 0xAF, 0x15), FromHex(0xF8, 0xC6, 0x27), FromHex(0xBA, 0x85, 0x23), FromHex(0xEB, 0xCD, 0x2E)),
                ("lime",       FromHex(0x5E, 0xA9, 0x18), FromHex(0x70, 0xB9, 0x19), FromHex(0x67, 0x75, 0x34), FromHex(0x76, 0xC4, 0x2B)),
                ("pink",       FromHex(0xD5, 0x65, 0x8F), FromHex(0xED, 0x8D, 0xAC), FromHex(0xA1, 0x4E, 0x4E), FromHex(0xE9, 0x84, 0xAA)),
                ("gray",       FromHex(0x36, 0x39, 0x3D), FromHex(0x3E, 0x44, 0x47), FromHex(0x39, 0x2A, 0x23), FromHex(0x48, 0x4E, 0x54)),
                ("light_gray", FromHex(0x7D, 0x7D, 0x73), FromHex(0x8E, 0x8E, 0x86), FromHex(0x87, 0x6B, 0x62), FromHex(0x99, 0x9B, 0x99)),
                ("cyan",       FromHex(0x15, 0x77, 0x88), FromHex(0x15, 0x89, 0x91), FromHex(0x56, 0x5B, 0x5B), FromHex(0x28, 0x8D, 0x99)),
                ("purple",     FromHex(0x64, 0x20, 0x9C), FromHex(0x79, 0x2A, 0xAC), FromHex(0x76, 0x46, 0x56), FromHex(0x7C, 0x3A, 0xB2)),
                ("blue",       FromHex(0x2C, 0x2E, 0x8F), FromHex(0x35, 0x39, 0x9D), FromHex(0x4A, 0x3B, 0x5B), FromHex(0x36, 0x48, 0xAA)),
                ("brown",      FromHex(0x60, 0x3B, 0x1F), FromHex(0x72, 0x47, 0x28), FromHex(0x4D, 0x33, 0x23), FromHex(0x6E, 0x4B, 0x30)),
                ("green",      FromHex(0x49, 0x5B, 0x24), FromHex(0x54, 0x6D, 0x1B), FromHex(0x4C, 0x53, 0x2A), FromHex(0x58, 0x74, 0x2B)),
                ("red",        FromHex(0x8E, 0x21, 0x21), FromHex(0xA1, 0x27, 0x22), FromHex(0x8F, 0x3D, 0x2E), FromHex(0xA6, 0x2C, 0x2C)),
                ("black",      FromHex(0x0E, 0x10, 0x16), FromHex(0x18, 0x18, 0x1D), FromHex(0x25, 0x16, 0x10), FromHex(0x1A, 0x1A, 0x20))
            };

            foreach (var entry in entries)
            {
                RegisterBlock($"minecraft:{entry.Dye}_concrete",
                    CreateStandardMaterial(shader, $"Demo {entry.Dye}_concrete", entry.Concrete, null, metallic: 0f, glossiness: .15f));
                RegisterBlock($"minecraft:{entry.Dye}_wool",
                    CreateStandardMaterial(shader, $"Demo {entry.Dye}_wool", entry.Wool, woolTex, metallic: 0f, glossiness: .05f));
                RegisterBlock($"minecraft:{entry.Dye}_terracotta",
                    CreateStandardMaterial(shader, $"Demo {entry.Dye}_terracotta", entry.Terracotta, null, metallic: 0f, glossiness: .18f));
                RegisterBlock($"minecraft:{entry.Dye}_stained_glass",
                    CreateStandardMaterial(shader, $"Demo {entry.Dye}_stained_glass", entry.Glass, stainedGlassTex, metallic: 0f, glossiness: .86f, transparent: true));
            }
        }

        private static Color FromHex(byte r, byte g, byte b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        private static void ConfigureTransparent(Material m)
        {
            m.SetFloat("_Mode", 3);
            m.SetInt("_SrcBlend", (int)BlendMode.One);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        private Texture2D BorderTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated cell border",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            // Standardシェーダは color * mainTexture を乗算するため、白背景に灰色枠で各ブロック固有色の暗い縁取りを作る。
            var borderColor = new Color(.62f, .62f, .62f, 1f);
            var bevelColor = new Color(.95f, .95f, .95f, 1f);
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                if (x < 2 || y < 2 || x > 29 || y > 29)
                    pixels[y * 32 + x] = borderColor;
                else if (x == 2 || y == 2 || x == 29 || y == 29)
                    pixels[y * 32 + x] = bevelColor;
                else
                    pixels[y * 32 + x] = Color.white;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D GlowstoneBorderTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated glowstone border",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var borderColor = new Color(.56f, .56f, .56f, 1f);
            var bevelColor = new Color(.94f, .94f, .94f, 1f);
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                if (x < 2 || y < 2 || x > 29 || y > 29)
                {
                    pixels[y * 32 + x] = borderColor;
                }
                else if (x == 2 || y == 2 || x == 29 || y == 29)
                {
                    pixels[y * 32 + x] = bevelColor;
                }
                else
                {
                    int cx = x / 2;
                    int cy = y / 2;
                    uint h = (uint)((cx * 73856093) ^ (cy * 19349663));
                    float shade = 0.80f + (h % 5) * 0.05f;
                    pixels[y * 32 + x] = new Color(shade, shade, shade, 1f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D CreateGlassFrameTexture(float interiorAlpha, float borderAlpha)
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated glass frame",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var borderColor = new Color(.74f, .74f, .74f, borderAlpha);
            var interiorColor = new Color(1f, 1f, 1f, interiorAlpha);
            var streakColor = new Color(1f, 1f, 1f, Mathf.Min(1f, interiorAlpha + 0.26f));
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                if (x < 2 || y < 2 || x > 29 || y > 29)
                {
                    pixels[y * 32 + x] = borderColor;
                }
                else if ((x >= 5 && x <= 8 && y == 18 + x) || (x >= 9 && x <= 11 && y == 16 + x))
                {
                    pixels[y * 32 + x] = streakColor;
                }
                else
                {
                    pixels[y * 32 + x] = interiorColor;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D CreateCoreGelTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated core gel",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var edgeColor = new Color(.78f, .78f, .78f, .72f);
            var shellColor = new Color(.98f, .98f, .98f, .44f);
            var coreColor = new Color(.86f, .86f, .86f, .86f);
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                if (x == 0 || y == 0 || x == 31 || y == 31)
                {
                    pixels[y * 32 + x] = edgeColor;
                }
                else if (x >= 7 && x <= 24 && y >= 7 && y <= 24)
                {
                    pixels[y * 32 + x] = coreColor;
                }
                else
                {
                    pixels[y * 32 + x] = shellColor;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D WoolWeaveTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated wool weave",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                int wx = (x / 2) & 1;
                int wy = (y / 2) & 1;
                float weave = (wx ^ wy) == 0 ? 0.94f : 1.00f;
                uint h = (uint)(((x / 2) * 2654435761u) ^ ((y / 2) * 2246822519u));
                float grain = ((h % 3) - 1) * 0.02f;
                float v = Mathf.Clamp01(weave + grain);
                pixels[y * 32 + x] = new Color(v, v, v, 1f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D ShroomlightTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated shroomlight",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                int bx = x / 4;
                int by = y / 4;
                uint h = (uint)((bx * 374761393) ^ (by * 668265263));
                float patch = 0.85f + (h % 4) * 0.05f;
                pixels[y * 32 + x] = new Color(patch, patch, patch, 1f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D TntTexture()
        {
            var texture = Own(new Texture2D(32, 32, TextureFormat.RGBA32, false)
            {
                name = "Generated TNT",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var red = new Color(.84f, .18f, .14f);
            var darkRed = new Color(.65f, .12f, .1f);
            var band = new Color(.94f, .92f, .86f);
            var letterBorder = new Color(.16f, .12f, .12f);
            var edgeBorder = new Color(.48f, .10f, .08f);
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                Color c = ((x / 4) % 2 == 0) ? red : darkRed;
                if (y >= 11 && y <= 20) c = band;
                if (y >= 13 && y <= 18 && ((x >= 5 && x <= 9) || (x >= 13 && x <= 18) || (x >= 22 && x <= 26)))
                    c = letterBorder;
                if (x < 2 || y < 2 || x > 29 || y > 29) c = edgeBorder;
                pixels[y * 32 + x] = c;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private Texture2D DottedLineTexture()
        {
            var texture = Own(new Texture2D(32, 4, TextureFormat.RGBA32, false)
            {
                name = "Generated dotted guide",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            });
            var transparent = new Color(1f, 1f, 1f, 0f);
            var pixels = new Color[32 * 4];
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < 32; x++)
            {
                pixels[y * 32 + x] = x < 16 ? Color.white : transparent;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private T Own<T>(T value) where T : Object { owned.Add(value); return value; }

        public void Dispose()
        {
            foreach (var value in owned) Release(value);
            owned.Clear();
            blockMaterials.Clear();
        }

        internal static void Release(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }
    }
}
