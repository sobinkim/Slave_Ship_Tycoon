using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class CaptainFruitAuraArt
    {
        private const int Width = 64;
        private const int Height = 44;
        private const int FrameCount = 16;
        private const int FloatingArrowFrameCount = 48;
        private const int UndertowFrameCount = 32;
        private const int UndertowWispLifetime = 24;
        private const int UndertowWispStagger = 3;
        private const float UndertowWispOpacity = 0.68f;
        private const int Columns = 4;
        private const int AtlasWidth = Width * Columns;

        private static readonly Color32 CharmOutline = new(226, 103, 140, 255);
        private static readonly Color32 Amber = new(240, 173, 53, 186);
        private static readonly Color32 PaleGold = new(255, 226, 127, 235);
        private static readonly Color32 Bronze = new(181, 132, 62, 151);
        private static readonly Color32 ShieldFill = new(156, 114, 47, 105);
        private static readonly Color32 ShieldShade = new(84, 59, 31, 76);
        private static readonly Color32 WindBlue = new(83, 166, 229, 148);
        private static readonly Color32 WindCore = new(164, 225, 250, 212);
        private static readonly Color32 FireRed = new(173, 61, 39, 147);
        private static readonly Color32 FireEdge = new(121, 49, 34, 186);
        private static readonly Color32 FireOrange = new(240, 114, 48, 186);
        private static readonly Color32 FireCore = new(255, 169, 63, 200);
        private static readonly Color32 FireHighlight = new(255, 222, 127, 212);
        private static readonly string[] FlameArrow =
        {
            "    g    ",
            "   dgd   ",
            "   ogo   ",
            "  dogod  ",
            "  ohgho  ",
            " dohghod ",
            "dohhghhod",
            "   dhd   ",
            "    h    ",
            "    g    ",
            "    h    ",
            "    g    ",
            "    h    ",
            "    h    ",
            "    h    ",
            "   oho   ",
            "  o h o  ",
            " fo h of ",
            " f  o  f "
        };

        private static readonly string[] UndertowHand =
        {
            "       hh      ",
            "      hhm      ",
            "   hh hhm h    ",
            "   hm hhm hm   ",
            "   hm hhm hmm  ",
            "   hm hhm hmm  ",
            "hh hm hhm hmm  ",
            "hm hm hhmmhm   ",
            " hmmmmhmmmm    ",
            "  hhhhhmmmm    ",
            "   hhhhhmmm    ",
            "    hhhmmmm    ",
            "     hhmmm     ",
            "     hhmm      ",
            "     hhmm      "
        };

        private readonly Dictionary<CommanderSkillType, (Texture2D Atlas, Sprite[] Frames)> clips = new();

        internal Sprite[] GetFrames(CommanderSkillType type)
        {
            if (clips.TryGetValue(type, out var clip)) return clip.Frames;
            if (type != CommanderSkillType.LightningStrike && type != CommanderSkillType.FleetQuickfire &&
                type != CommanderSkillType.FleetIronclad && type != CommanderSkillType.FireArrowRain &&
                type != CommanderSkillType.PetrifyingCharm && type != CommanderSkillType.Frost &&
                type != CommanderSkillType.Undertow)
                return null;

            int frameCount = type switch
            {
                CommanderSkillType.FireArrowRain => FloatingArrowFrameCount,
                CommanderSkillType.Undertow => UndertowFrameCount,
                _ => FrameCount
            };
            int atlasHeight = Height * (frameCount / Columns);
            var canvas = new AtlasCanvas(atlasHeight);
            for (int frame = 0; frame < frameCount; frame++)
            {
                canvas.SetFrame(frame);
                switch (type)
                {
                    case CommanderSkillType.LightningStrike: DrawLightning(canvas, frame); break;
                    case CommanderSkillType.FleetQuickfire: DrawQuickfire(canvas, frame); break;
                    case CommanderSkillType.FleetIronclad: DrawIronclad(canvas, frame); break;
                    case CommanderSkillType.FireArrowRain: DrawFloatingFireArrows(canvas, frame); break;
                    case CommanderSkillType.PetrifyingCharm: DrawCharm(canvas, frame); break;
                    case CommanderSkillType.Frost: DrawFrost(canvas, frame); break;
                    case CommanderSkillType.Undertow: DrawUndertow(canvas, frame); break;
                }
            }

            var atlas = new Texture2D(AtlasWidth, atlasHeight, TextureFormat.RGBA32, false)
            {
                name = $"{type} Captain Aura Atlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            atlas.SetPixels32(canvas.Pixels);
            atlas.Apply(false, true);

            var sprites = new Sprite[frameCount];
            for (int i = 0; i < sprites.Length; i++)
            {
                var rect = new Rect(i % Columns * Width, i / Columns * Height, Width, Height);
                sprites[i] = Sprite.Create(atlas, rect, new Vector2(0.5f, 0.5f), Width, 0, SpriteMeshType.FullRect);
                sprites[i].name = $"{type} Captain Aura {i + 1}";
                sprites[i].hideFlags = HideFlags.DontSave;
            }
            clips.Add(type, (atlas, sprites));
            return sprites;
        }

        internal void Release()
        {
            foreach (var clip in clips.Values)
            {
                foreach (Sprite sprite in clip.Frames) Object.Destroy(sprite);
                Object.Destroy(clip.Atlas);
            }
            clips.Clear();
        }

        private static void DrawCharm(AtlasCanvas canvas, int frame)
        {
            for (int i = 0; i < 4; i++)
            {
                float progress = Mathf.Repeat(frame / (float)FrameCount + i * 0.27f, 1f);
                int x = Mathf.RoundToInt(13f + i * 12f + Mathf.Sin(progress * Mathf.PI * 2f + i) * 4f);
                int y = Mathf.RoundToInt(30f - progress * 23f + i % 2 * 4f);
                float opacity = Mathf.Sin(progress * Mathf.PI) * 0.736f;
                CharmHeartArt.Draw((dx, dy, color) => canvas.Dot(x + dx, y + dy, color), opacity, CharmOutline);
                byte glintAlpha = (byte)(opacity * 170f);
                canvas.Dot(x - 5, y + 3, new Color32(255, 175, 189, glintAlpha));
                canvas.Dot(x + 4, y + 6, new Color32(249, 91, 140, glintAlpha));
            }
        }

        private static void DrawUndertow(AtlasCanvas canvas, int frame)
        {
            int middleAge = (frame + UndertowFrameCount - UndertowWispStagger) % UndertowFrameCount;
            int rightAge = (frame + UndertowFrameCount - 2 * UndertowWispStagger) % UndertowFrameCount;
            DrawUndertowWisp(canvas, frame, new Vector2(13f, 32f), -1);
            DrawUndertowWisp(canvas, middleAge, new Vector2(32f, 34f), -1);
            DrawUndertowWisp(canvas, rightAge, new Vector2(48f, 41f), 1);
        }

        private static void DrawUndertowWisp(AtlasCanvas canvas, int age, Vector2 origin, int direction)
        {
            for (int mote = 0; mote < 3; mote++)
            {
                int emission = 8 + mote * 5;
                float drift = (age - emission) / 12f;
                if (drift < 0f || drift >= 1f) continue;

                Vector2Int at = Vector2Int.RoundToInt(GetUndertowWispPosition(origin, direction, emission));
                int moteX = at.x + direction * (Mathf.RoundToInt(1f + 4f * drift) - mote % 2 * 2);
                int moteY = at.y + 4 - Mathf.RoundToInt(drift * (3f + mote));
                byte alpha = (byte)(116f * UndertowWispOpacity * (1f - drift));
                if (mote == 0 && drift < 0.35f)
                    canvas.Cross(moteX, moteY, new Color32(172, 247, 203, alpha),
                        new Color32(77, 205, 149, (byte)(alpha / 2)));
                else
                    canvas.Dot(moteX, moteY, new Color32(123, 235, 175, alpha));
            }

            if (age >= UndertowWispLifetime) return;
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 4f, age));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, UndertowWispLifetime, age));
            float opacity = UndertowWispOpacity * fadeIn * fadeOut;
            int halfHandHeight = UndertowHand.Length / 2;
            const int knuckleRow = 8;
            int handWidth = UndertowHand[0].Length;
            float firstGrasp = GetUndertowMotionStep(age, 1f, 6f) * (1f - GetUndertowMotionStep(age, 7f, 12f));
            float secondGrasp = GetUndertowMotionStep(age, 11f, 16f) * (1f - GetUndertowMotionStep(age, 17f, 23f));
            float spread = firstGrasp + 0.82f * secondGrasp;
            float wristSlope = direction * Mathf.Lerp(0.07f, -0.15f, spread);
            Vector2 hand = GetUndertowWispPosition(origin, direction, age);
            Vector2 wrist = new(hand.x - direction * 0.5f, hand.y + halfHandHeight);
            DrawUndertowArm(canvas, origin, wrist, wristSlope, direction, opacity);
            for (int row = 0; row < UndertowHand.Length; row++)
            {
                int y = Mathf.RoundToInt(wrist.y + row - 2 * halfHandHeight);
                float center = hand.x + wristSlope * (row - 2 * halfHandHeight);
                for (int column = 0; column < handWidth; column++)
                {
                    int sourceRow = row;
                    if (row < knuckleRow)
                    {
                        float curledLength = column < 3 ? 0.84f : column < 6 ? 0.60f : column < 10 ? 0.71f : 0.65f;
                        float fingerLength = Mathf.Lerp(curledLength, 1f, spread);
                        sourceRow = knuckleRow - Mathf.RoundToInt((knuckleRow - row) / fingerLength);
                        if (sourceRow < 0) continue;
                    }
                    Color32 color = UndertowHand[sourceRow][column] switch
                    {
                        'h' => new Color32(190, 250, 214, 222),
                        'm' => new Color32(86, 218, 157, 164),
                        _ => default
                    };
                    color.a = (byte)(color.a * opacity);
                    if (color.a == 0) continue;

                    int x = Mathf.RoundToInt(center) + direction * (column - handWidth / 2);
                    canvas.Dot(x, y, color);
                }
            }
        }

        private static void DrawUndertowArm(AtlasCanvas canvas, Vector2 origin, Vector2 wrist, float wristSlope,
            int direction, float opacity)
        {
            int rootY = Mathf.RoundToInt(origin.y);
            for (int y = Mathf.RoundToInt(wrist.y); y <= rootY; y++)
            {
                float rise = Mathf.InverseLerp(rootY, wrist.y, y);
                float wristTangent = wristSlope * (wrist.y - rootY) * rise * rise * (rise - 1f);
                int center = Mathf.RoundToInt(Mathf.SmoothStep(origin.x, wrist.x, rise) + wristTangent);
                int halfWidth = Mathf.RoundToInt(Mathf.Lerp(1f, 2f, rise));
                byte alpha = (byte)(174f * opacity * rise * (2f - rise));
                canvas.Line(center - halfWidth, y, center + halfWidth, y, new Color32(77, 204, 148, alpha));
                canvas.Dot(center - direction, y, new Color32(146, 244, 195, alpha));
            }
        }

        private static Vector2 GetUndertowWispPosition(Vector2 origin, int direction, int age)
        {
            float firstReach = GetUndertowMotionStep(age, 0f, 7f);
            float slip = GetUndertowMotionStep(age, 7f, 12f);
            float secondReach = GetUndertowMotionStep(age, 11f, 17f);
            float sink = GetUndertowMotionStep(age, 17f, UndertowWispLifetime);
            float rise = 18f * firstReach - 10f * slip + 7f * secondReach - 14f * sink;
            float inwardBend = 1.5f * (firstReach - 0.65f * slip + 0.65f * secondReach) * (1f - sink);
            return origin + new Vector2(-direction * inwardBend, -7f - rise);
        }

        private static float GetUndertowMotionStep(float age, float start, float end) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, age));

        private static void DrawFrost(AtlasCanvas canvas, int frame)
        {
            for (int i = 0; i < 6; i++)
            {
                float progress = Mathf.Repeat(frame / (float)FrameCount + i * 0.37f, 1f);
                int x = Mathf.RoundToInt(14f + i * 7f + Mathf.Sin(progress * Mathf.PI * 2f + i) * 1.5f);
                int y = Mathf.RoundToInt(9f + progress * 23f + i % 2 * 7f);
                byte alpha = (byte)(210f * Mathf.Sin(progress * Mathf.PI));
                Color32 core = new(219, 249, 255, alpha);
                Color32 edge = new(104, 192, 229, alpha);
                canvas.Cross(x, y, core, edge);
                if (i % 2 != 0) continue;

                canvas.Line(x, y - 3, x, y + 3, core);
                canvas.Line(x - 3, y - 2, x + 3, y + 2, edge);
                canvas.Line(x - 3, y + 2, x + 3, y - 2, edge);
                canvas.Dot(x + 4, y - 4, edge);
            }
        }

        private static void DrawLightning(AtlasCanvas canvas, int frame)
        {
            DrawArc(canvas, frame, 0, new(10, 9), new(12, 9));
            DrawArc(canvas, frame, 3, new(45, 7), new(9, 13));
            DrawArc(canvas, frame, 6, new(15, 16), new(-5, 14));
            DrawArc(canvas, frame, 9, new(28, 7), new(12, 2));
            DrawArc(canvas, frame, 12, new(53, 20), new(-11, 10));

            for (int i = 0; i < 10; i++)
            {
                int age = (frame + i * 5) % FrameCount;
                int x = i % 2 == 0 ? 9 + i : 54 - i;
                int y = 34 - age - i / 2;
                canvas.Dot(x + age % 3 - 1, y, age < 6 ? Amber : Bronze);
                if (age == 4 || age == 5) canvas.Cross(x, y, PaleGold, Amber);
            }
        }

        private static void DrawArc(AtlasCanvas canvas, int frame, int offset, Vector2Int origin, Vector2Int travel)
        {
            int age = (frame + offset) % 8;
            if (age >= 5) return;
            int variant = ((frame + offset) / 8 + offset) % 3;
            origin += new Vector2Int(variant - 1, (offset + variant) % 4 - 1);
            Vector2Int side = Vector2Int.RoundToInt(new Vector2(-travel.y, travel.x).normalized *
                (variant == 0 ? -3f : 3f));
            Vector2Int first = origin + travel / 3 + side;
            Vector2Int fork = origin + travel * 2 / 3 - side;
            Vector2Int end = origin + travel;
            Color32 core = age < 3 ? PaleGold : Amber;
            canvas.Line(origin.x, origin.y, first.x, first.y, Amber);
            canvas.Line(first.x, first.y, fork.x, fork.y, core);
            canvas.Line(fork.x, fork.y, end.x, end.y, core);
            Vector2Int branch = fork + travel / 4 - side * 2;
            canvas.Line(fork.x, fork.y, branch.x, branch.y, age < 3 ? Amber : Bronze);
            if (age < 2) canvas.Dot(end.x + travel.x / 5, end.y + travel.y / 5, Amber);
        }

        private static void DrawQuickfire(AtlasCanvas canvas, int frame)
        {
            for (int i = 0; i < 8; i++)
            {
                int age = (frame + i * 5) % FrameCount;
                int x = i % 2 == 0 ? 9 + i : 53 - i;
                int y = 36 - age * 2;
                int length = 4 + i % 3 * 2;
                canvas.Line(x, y + length, x + 2, y, WindBlue);
                canvas.Line(x + 2, y + 3, x + 2, y, WindCore);
                canvas.Dot(x + 4, y + length + 2, WindBlue);
                if (i % 3 == 0) canvas.Dot(x - 1, y - 2, WindCore);
            }
            for (int i = 0; i < 3; i++)
            {
                int x = 14 + (frame * 3 + i * 20) % 39;
                int y = 8 + i * 4;
                canvas.Line(x - 7, y + 1, x, y, WindBlue);
                canvas.Dot(x + 1, y, WindCore);
            }
        }

        private static void DrawIronclad(AtlasCanvas canvas, int frame)
        {
            for (int i = 0; i < 3; i++)
            {
                int phase = (frame + i * 5) % FrameCount;
                int x = 14 + i * 18;
                int bob = Mathf.RoundToInt(Mathf.Sin(phase * (2f * Mathf.PI / FrameCount)) * 4f);
                int y = 15 + bob;
                bool center = i == 1;
                DrawGuardShield(canvas, x, y, center ? 8 : 7, center ? 19 : 16, phase);

                DrawGuardParticles(canvas, x, y, phase);
            }
        }

        private static void DrawGuardParticles(AtlasCanvas canvas, int x, int y, int phase)
        {
            for (int i = 0; i < 5; i++)
            {
                int age = (phase + i * 3) % FrameCount;
                int side = i % 2 == 0 ? -1 : 1;
                int particleX = x + side * (5 + i / 2 + age / 5);
                int particleY = y + 9 + i % 3 * 2 - age;
                if (age >= 5 && age <= 6 && i % 2 == 0)
                    canvas.Cross(particleX, particleY, PaleGold, Amber);
                else
                    canvas.Dot(particleX, particleY, age < 8 ? Amber : ShieldFill);
            }
        }

        private static void DrawGuardShield(AtlasCanvas canvas, int x, int y, int width, int height, int phase)
        {
            int taperStart = height / 2;
            for (int row = 0; row < height; row++)
            {
                int halfWidth = row < 3 ? width * (row + 1) / 3
                    : row < taperStart ? width
                    : width * (height - 1 - row) / (height - taperStart);
                int left = x - halfWidth;
                int right = x + halfWidth;
                int lineY = y + row;
                canvas.Line(left, lineY + 1, right, lineY + 1, ShieldShade);
                if (halfWidth > 1)
                    canvas.Line(left + 1, lineY, right - 1, lineY, ShieldFill);

                Color32 rim = phase < 4 && row <= 6 ? PaleGold : Amber;
                canvas.Dot(left, lineY, rim);
                canvas.Dot(right, lineY, row < 4 ? rim : Bronze);
                if (row <= 2 || row >= height - 2)
                    canvas.Line(left, lineY, right, lineY, row <= 2 ? rim : Bronze);
            }

            int emblemY = y + height / 2 - 1;
            canvas.Line(x, emblemY - 3, x, emblemY + 3, Bronze);
            canvas.Line(x - 3, emblemY, x + 3, emblemY, Bronze);
            canvas.Dot(x, emblemY, phase < 4 ? PaleGold : Amber);
        }

        private static void DrawFloatingFireArrows(AtlasCanvas canvas, int frame)
        {
            for (int i = 0; i < 3; i++)
                DrawFallingEmbers(canvas, frame, i);
            for (int i = 0; i < 3; i++)
            {
                var (center, pitch) = GetFireArrowPose(frame, i);
                DrawFireArrow(canvas, center, (frame / 2 + i) % 4, pitch);
            }
        }

        private static (Vector2 Center, float Pitch) GetFireArrowPose(int frame, int arrow)
        {
            float phase = 2f * Mathf.PI * frame / FloatingArrowFrameCount;
            Vector2 drift = arrow switch
            {
                0 => new(Mathf.Sin(phase) * 5.5f + Mathf.Sin(phase * 2f + 0.5f) * 1.2f,
                    Mathf.Cos(phase + 0.4f) * 3.3f + Mathf.Sin(phase * 3f) * 0.9f),
                1 => new(Mathf.Sin(phase * 2f + 1.7f) * 3.6f + Mathf.Cos(phase - 0.6f) * 1.7f,
                    Mathf.Cos(phase * 2f + 1.1f) * 2.5f + Mathf.Sin(phase - 0.6f) * 1.6f),
                _ => new(Mathf.Cos(phase - 1.1f) * 4.7f + Mathf.Sin(phase * 3f + 0.8f) * 1.3f,
                    Mathf.Sin(phase - 1.1f) * 3.6f + Mathf.Sin(phase * 2f + 0.8f) * 1.5f)
            };
            Vector2 formationPoint = arrow switch
            {
                0 => new Vector2(24f, 16f),
                1 => new Vector2(15f, 29f),
                _ => new Vector2(34f, 31f)
            };
            float pitch = Mathf.Sin(phase * (arrow == 1 ? 2f : 1f) + arrow * 2.1f) * 0.15f;
            return (formationPoint + drift, pitch);
        }

        private static void DrawFallingEmbers(AtlasCanvas canvas, int frame, int arrow)
        {
            const int Lifetime = 21;
            const int SpawnInterval = 6;
            for (int emission = 0; emission < FloatingArrowFrameCount; emission += SpawnInterval)
            {
                int spawnFrame = emission + arrow * 2;
                int age = (frame - spawnFrame + FloatingArrowFrameCount) % FloatingArrowFrameCount;
                if (age >= Lifetime) continue;

                var (origin, pitch) = GetFireArrowPose(spawnFrame, arrow);
                float progress = age / (float)Lifetime;
                float drift = (emission / SpawnInterval % 2 == 0 ? -6f : 5f) * progress;
                int x = Mathf.RoundToInt(origin.x - 5f + drift);
                int y = Mathf.RoundToInt(origin.y - 5f * pitch + 2f + 3f * progress + 10f * progress * progress);
                float opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 1f, progress));
                Color32 core = progress < 0.58f ? FireHighlight : FireOrange;
                Color32 edge = progress < 0.68f ? FireOrange : FireRed;
                core.a = (byte)(245f * opacity);
                edge.a = (byte)(edge.a * opacity);
                if (progress < 0.68f)
                {
                    canvas.Cross(x, y, core, edge);
                    canvas.Cross(x + 1, y - 1, edge, edge);
                    canvas.Dot(x, y - 1, core);
                    canvas.Dot(x, y - 3, edge);
                    canvas.Dot(x - 2, y + 2, edge);
                }
                else
                    canvas.Dot(x, y, core);
            }
        }

        private static void DrawFireArrow(AtlasCanvas canvas, Vector2 center, int flicker, float pitch)
        {
            int x = Mathf.RoundToInt(center.x);
            int y = Mathf.RoundToInt(center.y);
            bool mirror = flicker >= 2;
            for (int row = 0; row < FlameArrow.Length; row++)
            {
                string pixels = FlameArrow[row];
                int offsetX = 10 - row;
                int rowY = y + Mathf.RoundToInt(offsetX * pitch);
                for (int column = 0; column < pixels.Length; column++)
                {
                    Color32 color = pixels[column] switch
                    {
                        'f' => FireRed,
                        'd' => FireEdge,
                        'o' => FireOrange,
                        'h' => FireCore,
                        'g' => FireHighlight,
                        _ => default
                    };
                    if (color.a == 0) continue;
                    int offset = mirror ? 4 - column : column - 4;
                    canvas.Dot(x + offsetX, rowY + offset, color);
                }
            }

            int lean = mirror ? -1 : 1;
            int tail = x + 10 - FlameArrow.Length;
            int tailY = y + Mathf.RoundToInt((tail - x) * pitch);
            canvas.Dot(tail, tailY - lean * 2, FireOrange);
            canvas.Dot(tail - 2 - flicker % 2, tailY + lean, FireRed);
            canvas.Dot(tail + 3, tailY - lean * 5, FireRed);
        }

        private sealed class AtlasCanvas
        {
            internal readonly Color32[] Pixels;
            private int xOffset;
            private int yOffset;

            internal AtlasCanvas(int height) => Pixels = new Color32[AtlasWidth * height];

            internal void SetFrame(int frame)
            {
                xOffset = frame % Columns * Width;
                yOffset = frame / Columns * Height;
            }

            internal void Dot(int x, int y, Color32 color)
            {
                if ((uint)x >= Width || (uint)y >= Height) return;
                int index = (yOffset + Height - 1 - y) * AtlasWidth + xOffset + x;
                if (color.a >= Pixels[index].a) Pixels[index] = color;
            }

            internal void Cross(int x, int y, Color32 core, Color32 edge)
            {
                Dot(x - 1, y, edge);
                Dot(x + 1, y, edge);
                Dot(x, y - 1, edge);
                Dot(x, y + 1, edge);
                Dot(x, y, core);
            }

            internal void Line(int x, int y, int endX, int endY, Color32 color)
            {
                int dx = Mathf.Abs(endX - x);
                int dy = -Mathf.Abs(endY - y);
                int stepX = x < endX ? 1 : -1;
                int stepY = y < endY ? 1 : -1;
                int error = dx + dy;
                while (true)
                {
                    Dot(x, y, color);
                    if (x == endX && y == endY) return;
                    int doubledError = 2 * error;
                    if (doubledError >= dy) { error += dy; x += stepX; }
                    if (doubledError <= dx) { error += dx; y += stepY; }
                }
            }
        }
    }
}
