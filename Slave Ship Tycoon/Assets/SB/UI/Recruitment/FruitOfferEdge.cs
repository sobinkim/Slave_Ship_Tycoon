using SB.Scripts.Commander;
using UnityEngine;
using UnityEngine.UIElements;

namespace SB.UI.Recruitment
{
    internal sealed class FruitOfferEdge : VisualElement
    {
        private static readonly string[] Lightning =
        {
            "......xx.", ".....xx..", "....xx...", "...xx....", "..xxxxxx.",
            ".....xx..", "....xx...", "...xx....", "..x......"
        };
        private static readonly string[] Quickfire =
        {
            ".........", ".xxxx....", ".....xx..", ".........", "xxxxxxxx.",
            "......xxx", ".........", "..xxxx...", ".....xx.."
        };
        private static readonly string[] Ironclad =
        {
            "xxxxxxxxx", "xx.....xx", "x...x...x", "x..xxx..x", "x...x...x",
            ".x.....x.", ".xx...xx.", "..xx.xx..", "....x...."
        };
        private static readonly string[] Fire =
        {
            ".......x.", "......xx.", "....xxx..", "...xxxx..", "..xxxxx..",
            ".xx.xxx..", ".xxxxx...", "..xxx....", "...x....."
        };
        private static readonly string[] Heart =
        {
            ".xxx.xxx.", "xxxxxxxxx", "xxxx.xxxx", "xxxxxxxxx", ".xxxxxxx.",
            "..xxxxx..", "...xxx...", "....x....", "........."
        };
        private static readonly string[] Frost =
        {
            "....x....", "..x.x.x..", "...xxx...", ".x..x..x.", "xxxxxxxxx",
            ".x..x..x.", "...xxx...", "..x.x.x..", "....x...."
        };
        private static readonly string[] Undertow =
        {
            "...x.....", ".x.xx.x..", ".x.xx.x..", ".x.xxxx.x", "xxxxxxxxx",
            ".xxxxxxx.", "...xxxx..", "...xxx...", "...xxx..."
        };
        private static readonly string[] WaveCarving =
        {
            "........hhhhhhh....",
            ".....hhhmmmmmmmhh..",
            "...hhmmmmddddmmmh..",
            "..hhmmmddd..ddmmmh.",
            ".hhmmdd......dmmmh.",
            ".hmmdd....hhhdmmmh.",
            "hhmdd....hmmmdmmh..",
            "hmmd.....hmmmmmhh..",
            "hmmd......hhhhh....",
            "hmmd...............",
            "hmmd...............",
            "hmmdd..............",
            "hmmd...............",
            "hmd................",
            "hmd................",
            "hd................."
        };

        private static readonly Color32 ShellInk = new(17, 24, 25, 255);
        private static readonly Color32 MetalDark = new(39, 54, 53, 255);
        private static readonly Color32 MetalMid = new(65, 85, 80, 255);
        private static readonly Color32 MetalLight = new(102, 123, 110, 255);
        private static readonly Color32 AgedBrass = new(166, 137, 83, 255);

        private readonly CommanderSkillType fruit;
        private readonly float offset;
        private readonly string[] glyph;
        private int depth = 1;
        private float impact;

        public Color Accent { get; }

        public FruitOfferEdge(CommanderSkillType fruit)
        {
            this.fruit = fruit;
            offset = (int)fruit * 0.31f;
            pickingMode = PickingMode.Ignore;
            (Accent, glyph) = fruit switch
            {
                CommanderSkillType.LightningStrike => (new Color32(255, 210, 90, 255), Lightning),
                CommanderSkillType.FleetQuickfire => (new Color32(94, 217, 253, 255), Quickfire),
                CommanderSkillType.FleetIronclad => (new Color32(226, 191, 114, 255), Ironclad),
                CommanderSkillType.FireArrowRain => (new Color32(255, 127, 62, 255), Fire),
                CommanderSkillType.PetrifyingCharm => (new Color32(255, 134, 195, 255), Heart),
                CommanderSkillType.Frost => (new Color32(161, 242, 255, 255), Frost),
                CommanderSkillType.Undertow => (new Color32(132, 233, 172, 255), Undertow),
                _ => (new Color32(242, 208, 130, 255), null)
            };
            generateVisualContent += Draw;
            schedule.Execute(MarkDirtyRepaint).Every(40);
        }

        public void SetDepth(int value)
        {
            depth = value;
            MarkDirtyRepaint();
        }

        public void SetImpact(float value)
        {
            impact = value;
            MarkDirtyRepaint();
        }

        internal void DrawFrame(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (area.width < 220f || area.height < 300f) return;

            var painter = context.painter2D;
            DrawSteppedPlate(painter, area, 21f, ShellInk);
            DrawSteppedPlate(painter, Inset(area, 5f), 17f, MetalDark);
            DrawSteppedPlate(painter, Inset(area, 11f), 14f, MetalMid);
            DrawSteppedPlate(painter, Inset(area, 22f), 9f, MetalDark);
            DrawSteppedPlate(painter, Inset(area, 28f), 7f, ShellInk);

            Color rail = Color.Lerp(MetalMid, MetalLight, 0.70f);
            Pixel(painter, new Vector2(area.center.x, 16f), area.width - 102f, 4f, rail);
            Pixel(painter, new Vector2(area.center.x, area.yMax - 17f), area.width - 104f, 4f, rail);
            DrawCrest(painter, new Rect(area.center.x - 36f, 5f, 72f, 22f));
            DrawCrest(painter, new Rect(area.center.x - 36f, area.yMax - 27f, 72f, 22f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = area.center.x + side * (area.width * 0.5f - 16f);
                Pixel(painter, new Vector2(x, area.center.y), 5f, area.height - 156f, rail);
                DrawFrameRivet(painter, new Vector2(x, area.center.y - area.height * 0.25f));
                DrawFrameRivet(painter, new Vector2(x, area.center.y + area.height * 0.25f));

                DrawWaveCarving(painter, new Vector2(side < 0 ? 9f : area.xMax - 9f, 6f),
                    new Vector2(-side, 1f));
                DrawWaveCarving(painter, new Vector2(side < 0 ? 9f : area.xMax - 9f, area.yMax - 8f),
                    new Vector2(-side, -1f));
            }

        }

        private void DrawCrest(Painter2D painter, Rect area)
        {
            DrawSteppedPlate(painter, area, 10f, ShellInk);
            DrawSteppedPlate(painter, Inset(area, 3f), 7f, MetalMid);
            DrawSteppedPlate(painter, Inset(area, 6f), 4f, MetalDark);
            Pixel(painter, area.center, 8f, 16f, AgedBrass);
            Pixel(painter, area.center, 16f, 8f, AgedBrass);
            Pixel(painter, area.center, 6f, 6f, Accent);
        }


        // Pixel silhouettes of the hook, shield, and net used on the ship sails.
        private static readonly string[] SailHook =
        {
            ".xx............", "xxxx...........", "x..x...........", "xxxx...........",
            ".xxx.......x...", "..xxx......xx..", "..xxx......xxx.", "..xx.......xxx.",
            "...xx......xxxx", "...xx.......xxx", "...xxx......xx.", "...xxx.....xx..",
            "....xxx...xxx..", ".....xxxxxxx...", "......xxxxx...."
        };
        private static readonly string[] SailShield =
        {
            "......xx.......", "....xxxxxx.....", "xxxxxxxxxxxxxx.", "xxx........xxxx",
            "xxx...xx....xxx", "xxx..xxxx...xxx", "xxx.xxxxxx..xxx", ".xx.xxxxxx..xxx",
            ".xx..xxxx..xxxx", ".xxx..xx...xxx.", "..xxx.....xxxx.", "...xxx...xxxx..",
            "....xxxxxxxx...", ".....xxxxxx....", "......xxx......"
        };
        private static readonly string[] SailNet =
        {
            "......xx.......", "......xx.......", "......xx.......", ".....xx.xx.....",
            "....xx...xx....", "...xxx...xxxxxx", "xxxx.xxxx...xxx", "xxx...xxx...x..",
            "..xx..xxxx.xx..", "...xxx...xxx...", "....xx...xxx...", "....xxx.xx.....",
            "......xxx......", ".......xx......", ".......x......."
        };

        internal void DrawRoleSocket(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (area.width < 20f || area.height < 20f) return;

            float size = Mathf.Max(1f, Mathf.Floor(Mathf.Min(area.width, area.height) / 19f));
            var painter = context.painter2D;
            string[] emblem = fruit switch
            {
                CommanderSkillType.FleetIronclad => SailShield,
                CommanderSkillType.Frost or CommanderSkillType.PetrifyingCharm => SailNet,
                _ => SailHook
            };
            DrawGlyph(painter, area.center, new Color32(237, 207, 151, 255), size, emblem);
        }

        private void DrawWaveCarving(Painter2D painter, Vector2 origin, Vector2 direction)
        {
            const float unit = 5f;
            Color ridge = Color.Lerp(new Color32(148, 163, 141, 255), Accent, 0.38f);
            for (int row = 0; row < WaveCarving.Length; row++)
            {
                string pixels = WaveCarving[row];
                for (int column = 0; column < pixels.Length; column++)
                {
                    char shade = pixels[column];
                    if (shade == '.') continue;
                    Color color = shade == 'h' ? ridge : shade == 'm' ? MetalMid : MetalDark;
                    int first = column;
                    while (column + 1 < pixels.Length && pixels[column + 1] == shade) column++;
                    Vector2 at = origin + new Vector2(direction.x * (first + column) * 0.5f, direction.y * row) * unit;
                    Pixel(painter, at, (column - first + 1) * unit, unit, color);
                }
            }
        }

        private static void DrawFrameRivet(Painter2D painter, Vector2 at)
        {
            Pixel(painter, at, 13f, 9f, ShellInk);
            Pixel(painter, at, 9f, 13f, ShellInk);
            Pixel(painter, at, 7f, 7f, AgedBrass);
            Pixel(painter, at + new Vector2(-2f, -2f), 3f, 3f, MetalLight);
        }

        private static Rect Inset(Rect rect, float amount) =>
            new(rect.x + amount, rect.y + amount, rect.width - amount * 2f, rect.height - amount * 2f);

        internal static void DrawEffectSwitchPlate(MeshGenerationContext context)
        {
            Rect area = context.visualElement.contentRect;
            if (area.width < 24f || area.height < 18f) return;
            var painter = context.painter2D;
            DrawSteppedPlate(painter, area, 12f, ShellInk);
            DrawSteppedPlate(painter, Inset(area, 2f), 10f, AgedBrass);
            DrawSteppedPlate(painter, Inset(area, 5f), 7f, new Color32(78, 57, 42, 255));
        }

        private static void DrawSteppedPlate(Painter2D painter, Rect rect, float corner, Color color)
        {
            float step = Mathf.Floor(corner * 0.5f);
            painter.fillColor = color;
            painter.BeginPath();
            for (int i = 0; i < 4; i++)
            {
                Vector2 start = i switch
                {
                    0 => new Vector2(rect.xMin, rect.yMin),
                    1 => new Vector2(rect.xMax, rect.yMin),
                    2 => new Vector2(rect.xMax, rect.yMax),
                    _ => new Vector2(rect.xMin, rect.yMax)
                };
                Vector2 along = i switch
                {
                    0 => Vector2.right,
                    1 => Vector2.up,
                    2 => Vector2.left,
                    _ => Vector2.down
                };
                Vector2 previous = new(-along.y, along.x);
                Vector2 first = start + previous * corner;
                if (i == 0) painter.MoveTo(first);
                else painter.LineTo(first);
                painter.LineTo(start + previous * step);
                painter.LineTo(start + previous * step + along * step);
                painter.LineTo(start + along * step);
                painter.LineTo(start + along * corner);
            }
            painter.ClosePath();
            painter.Fill();
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect bounds = contentRect;
            if (bounds.width < 72f || bounds.height < 72f) return;

            float time = Time.unscaledTime + offset;
            float strength = depth == 0 ? 1f : 0.55f;
            Color light = Color.Lerp(Accent, Color.white, Mathf.Clamp01(0.33f + impact * 0.6f));
            var painter = context.painter2D;
            var frame = new Rect(7f, 7f, bounds.width - 14f, bounds.height - 14f);
            if (impact > 0f)
                StrokeFrame(painter, frame, WithOpacity(light, impact * 0.72f), 4f + impact * 8f);

            float activeEdge = frame.width + frame.height;
            float progress = Mathf.Repeat(time * Speed(fruit), activeEdge);
            for (int i = 0; i < 5; i++)
            {
                float tail = i / 5f;
                float travel = Mathf.Repeat(progress - i * 7f, activeEdge);
                bool top = travel <= frame.width;
                Vector2 at = top ? new Vector2(frame.xMin + travel, frame.yMin) :
                    new Vector2(frame.xMax, frame.yMin + travel - frame.width);
                Pixel(painter, at, top ? 8f : 3f, top ? 3f : 8f, WithOpacity(light, (1f - tail) * strength * 0.42f));
            }

        }

        private static void StrokeFrame(Painter2D painter, Rect frame, Color color, float width)
        {
            painter.strokeColor = color;
            painter.lineWidth = width;
            const float bevel = 13f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(frame.xMin + bevel, frame.yMin));
            painter.LineTo(new Vector2(frame.xMax - bevel, frame.yMin));
            painter.LineTo(new Vector2(frame.xMax, frame.yMin + bevel));
            painter.LineTo(new Vector2(frame.xMax, frame.yMax - bevel));
            painter.LineTo(new Vector2(frame.xMax - bevel, frame.yMax));
            painter.LineTo(new Vector2(frame.xMin + bevel, frame.yMax));
            painter.LineTo(new Vector2(frame.xMin, frame.yMax - bevel));
            painter.LineTo(new Vector2(frame.xMin, frame.yMin + bevel));
            painter.ClosePath();
            painter.Stroke();
        }

        private void DrawGlyph(Painter2D painter, Vector2 at, Color color, float size, string[] emblem = null)
        {
            string[] glyph = emblem ?? this.glyph;
            if (glyph == null)
            {
                Pixel(painter, at, 8f, 8f, color);
                return;
            }

            Vector2 start = at - new Vector2(glyph[0].Length - 1f, glyph.Length - 1f) * (size * 0.5f);
            painter.fillColor = color;
            painter.BeginPath();
            for (int row = 0; row < glyph.Length; row++)
            {
                for (int column = 0; column < glyph[row].Length; column++)
                {
                    if (glyph[row][column] != 'x') continue;
                    int runStart = column;
                    while (column + 1 < glyph[row].Length && glyph[row][column + 1] == 'x') column++;

                    float x = Mathf.Round(start.x + (runStart - 0.5f) * size);
                    float y = Mathf.Round(start.y + (row - 0.5f) * size);
                    float end = x + (column - runStart + 1) * size;
                    painter.MoveTo(new Vector2(x, y));
                    painter.LineTo(new Vector2(end, y));
                    painter.LineTo(new Vector2(end, y + size));
                    painter.LineTo(new Vector2(x, y + size));
                    painter.ClosePath();
                }
            }
            painter.Fill();
        }

        private static float Speed(CommanderSkillType skill) => skill switch
        {
            CommanderSkillType.FleetQuickfire => 490f,
            CommanderSkillType.LightningStrike => 420f,
            CommanderSkillType.FleetIronclad => 190f,
            CommanderSkillType.Frost => 220f,
            _ => 310f
        };

        private static Color WithOpacity(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        internal static void DrawCompass(MeshGenerationContext context)
        {
            Vector2 center = context.visualElement.contentRect.center;
            var painter = context.painter2D;
            painter.strokeColor = new Color32(135, 110, 69, 255);
            painter.lineWidth = 2.5f;
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(-31f, -31f));
            painter.LineTo(center + new Vector2(31f, -31f));
            painter.LineTo(center + new Vector2(31f, 31f));
            painter.LineTo(center + new Vector2(-31f, 31f));
            painter.ClosePath();
            painter.Stroke();
            painter.strokeColor = new Color32(209, 169, 99, 255);
            painter.BeginPath();
            painter.MoveTo(center + new Vector2(0f, -43f));
            painter.LineTo(center + new Vector2(9f, -9f));
            painter.LineTo(center + new Vector2(40f, 0f));
            painter.LineTo(center + new Vector2(9f, 9f));
            painter.LineTo(center + new Vector2(0f, 40f));
            painter.LineTo(center + new Vector2(-9f, 9f));
            painter.LineTo(center + new Vector2(-40f, 0f));
            painter.LineTo(center + new Vector2(-9f, -9f));
            painter.ClosePath();
            painter.Stroke();
            Pixel(painter, center, 8f, 8f, painter.strokeColor);
        }

        private static void Pixel(Painter2D painter, Vector2 center, float width, float height, Color color)
        {
            float x = Mathf.Round(center.x - width * 0.5f);
            float y = Mathf.Round(center.y - height * 0.5f);
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, y));
            painter.LineTo(new Vector2(x + width, y));
            painter.LineTo(new Vector2(x + width, y + height));
            painter.LineTo(new Vector2(x, y + height));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
