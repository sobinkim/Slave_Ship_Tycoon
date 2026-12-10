using System;
using System.Collections.Generic;
using SB.Core;
using SB.Core.EventBus;
using UnityEngine;
using UnityEngine.Events;

namespace SB.Scripts.Fleet.Effects
{
    internal sealed class FrontlineBulwark : MonoBehaviour
    {
        private const float FormSeconds = .32f;
        private const float BreakSeconds = .65f;
        private const int CrackLayers = 3;
        private const int FragmentColumns = 3;
        private const int FragmentRows = 6;
        private const float HitSeconds = .24f;
        private const int WallSortingOrder = -100;
        private const float WallWidthPerHull = .91f;
        private const int WallSpriteWidth = 48;
        private const int WallSpriteHeight = 112;
        private const int WallBasePixel = 7;
        private const int WallCrownPixel = 107;
        private const int WallParapetPixel = 96;
        private const int WallFaceLeft = 10;
        private const int WallFaceRight = 39;
        private const int LowerJointPixel = 39;
        private const int UpperJointPixel = 68;
        private const int CrownHeight = WallCrownPixel - WallParapetPixel;
        private const int CrownLedgeHeight = 5;
        private const int CrownLeft = 8;
        private const int CrownRight = 42;
        // Transparent margins in the Ironclad Defender body sprite.
        private const float DefenderFlagPadding = 179f / 1254f;
        private const float DefenderKeelPadding = 122f / 1254f;
        private static readonly Color Crest = new Color(.86f, .96f, 1f, .94f);

        private sealed class Segment
        {
            public Ship Ship;
            public EntityHealth Health;
            public int Generation;
            public Vector2Int Slot;
            public FleetEffectReceiver Receiver;
            public SpriteRenderer Hull;
            public ShipWaterContact Water;
            public SpriteRenderer Ripple;
            public UnityAction Hit;
            public float HitUntil;
            public float ImpactY;

            public bool IsStanding => Ship != null && Ship.isActiveAndEnabled && !Ship.IsDead &&
                Ship.SpawnGeneration == Generation && Ship.myShipData.SpawnSlot == Slot;
            public float HeightAtWater => Water != null ? Water.SurfaceWorldY : Hull.bounds.min.y;
        }

        private struct Fragment
        {
            public SpriteRenderer Renderer;
            public Sprite Sprite;
            public Vector3 Position;
            public Vector2 Drift;
            public float Delay;
            public float Spin;
        }

        private Segment[] segments;
        private Texture2D crackTexture;
        private Texture2D fragmentTexture;
        private SpriteRenderer breakWave;
        private Vector3 breakOrigin;
        private SpriteRenderer[] cracks;
        private Sprite[] crackSprites;
        private Fragment[] fragments;
        private Color32[] wallPixels;
        private float crackDamage;
        private SpriteRenderer barrier;
        private Texture2D wallTexture;
        private Texture2D rippleTexture;
        private Sprite wallSprite;
        internal Sprite PassiveIcon { get; private set; }
        private Sprite rippleSprite;
        private Transform formationAnchor;
        private Vector3 wallOffset;
        private Vector3 wallCenter;
        private float wallWidth;
        private float wallHeight;
        private float startedAt;
        private float brokeAt;
        private int brokenSegment = -1;

        internal float IncomingDamageMultiplier { get; private set; }
        internal float CreatureSpeedMultiplier { get; set; } = .6f;
        internal bool IsHolding => isActiveAndEnabled && segments != null && brokenSegment < 0 &&
            Array.TrueForAll(segments, segment => segment.IsStanding);

        internal bool MatchesDefenders(IReadOnlyList<Ship> escorts)
        {
            if (!IsHolding) return false;

            foreach (Segment segment in segments)
            {
                bool found = false;
                foreach (Ship escort in escorts)
                {
                    if (escort != segment.Ship) continue;
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            return true;
        }

        internal float GetCreatureMovementMultiplier(SpriteRenderer body)
        {
            if (barrier == null || !barrier.enabled || !IsHolding ||
                body == null || !body.enabled || body.sprite == null) return 1f;

            Bounds wall = barrier.bounds;
            Bounds creature = body.bounds;
            // Use the solid part of the sprite. The crown and the transparent margins do not slow creatures.
            float wallLeft = wall.min.x + wall.size.x * (WallFaceLeft / (float)WallSpriteWidth);
            float wallRight = wall.min.x + wall.size.x * ((WallFaceRight + 1f) / WallSpriteWidth);
            float wallBottom = wall.min.y + wall.size.y * (WallBasePixel / (float)WallSpriteHeight);
            float wallTop = wall.min.y + wall.size.y * (WallParapetPixel / (float)WallSpriteHeight);
            bool touching = creature.max.x >= wallLeft && creature.min.x <= wallRight &&
                creature.max.y >= wallBottom && creature.min.y <= wallTop;
            return touching ? Mathf.Clamp(CreatureSpeedMultiplier, .1f, 1f) : 1f;
        }

        internal static FrontlineBulwark TryCreate(Transform parent, IReadOnlyList<Ship> escorts, float multiplier,
            IReadOnlyList<Transform> escortSpawnPoints)
        {
            const int rows = PlayerFleetLoadout.RowCount;
            const int columns = PlayerFleetLoadout.ColumnCount;
            var defenders = new Segment[columns, rows];
            foreach (Ship ship in escorts)
            {
                if (ship == null || !ship.isActiveAndEnabled || ship.IsDead) continue;
                Vector2Int slot = ship.myShipData.SpawnSlot;
                if (slot.x < 0 || slot.x >= columns || slot.y < 0 || slot.y >= rows) continue;

                if (ship.FormationType != EscortFormationType.Defense) continue;
                var receiver = ship.GetCompo<FleetEffectReceiver>();
                defenders[slot.x, slot.y] = new Segment
                {
                    Ship = ship,
                    Health = ship.GetCompo<EntityHealth>(),
                    Generation = ship.SpawnGeneration,
                    Slot = slot,
                    Receiver = receiver,
                    Hull = ship.GetCompo<EntityAnimator>()?.RuntimeAnimator?.GetComponent<SpriteRenderer>(),
                    Water = ship.GetComponentInChildren<ShipWaterContact>()
                };
            }

            // If several columns qualify, use the one closest to the wall.
            for (int column = columns - 1; column >= 0; column--)
            {
                int row = 0;
                while (row < rows && defenders[column, row] != null) row++;
                if (row != rows) continue;

                var segments = new Segment[rows];
                for (row = 0; row < rows; row++)
                    segments[row] = defenders[column, row];

                var root = new GameObject("Frontline Bulwark");
                root.transform.SetParent(parent, false);
                var wall = root.AddComponent<FrontlineBulwark>();
                wall.Bind(segments, Mathf.Clamp01(multiplier), escortSpawnPoints);
                return wall;
            }
            return null;
        }

        private void Bind(Segment[] front, float multiplier, IReadOnlyList<Transform> escortSpawnPoints)
        {
            segments = front;
            IncomingDamageMultiplier = multiplier;
            startedAt = Time.time;

            if (Array.TrueForAll(segments, segment => segment.Hull != null))
            {
                CacheWallGeometry(escortSpawnPoints);
                BuildSprites();
                barrier = CreateRenderer("Energy wall", wallSprite, front[0].Hull, 0);
                barrier.sortingOrder = WallSortingOrder;
                BuildCracks();
            }

            foreach (Segment segment in segments)
            {
                if (segment.Receiver != null) segment.Receiver.FrontlineBulwark = this;
                if (barrier == null) continue;
                segment.Ripple = CreateRenderer("Local impact ripple", rippleSprite, barrier, 2);
                segment.Hit = () => segment.HitUntil = Time.time + HitSeconds;
                segment.Ship.OnHitEvent.AddListener(segment.Hit);
            }
        }

        private SpriteRenderer CreateRenderer(string objectName, Sprite image, SpriteRenderer reference, int orderOffset)
        {
            var item = new GameObject(objectName);
            item.transform.SetParent(transform, false);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = image;
            renderer.sortingLayerID = reference.sortingLayerID;
            renderer.sortingOrder = reference.sortingOrder + orderOffset;
            renderer.enabled = false;
            return renderer;
        }

        private void LateUpdate()
        {
            if (segments == null) return;
            if (brokenSegment < 0)
            {
                brokenSegment = Array.FindIndex(segments, segment => !segment.IsStanding);
                if (brokenSegment < 0)
                {
                    if (barrier != null) DrawWall();
                    return;
                }
                brokeAt = Time.time;
                if (barrier != null && barrier.enabled) BeginFracture();
            }

            float progress = Mathf.Clamp01((Time.time - brokeAt) / BreakSeconds);
            if (fragments != null) DrawFracture(progress);
            if (progress >= 1f) Destroy(gameObject);
        }

        private static Transform GetFrontSlot(IReadOnlyList<Transform> points, int row)
        {
            int index = PlayerFleetLoadout.GetEscortSlotIndex(PlayerFleetLoadout.ColumnCount - 1, row);
            return points != null && index >= 0 && index < points.Count ? points[index] : null;
        }

        private void CacheWallGeometry(IReadOnlyList<Transform> escortSpawnPoints)
        {
            int middleRow = segments.Length / 2;
            formationAnchor = GetFrontSlot(escortSpawnPoints, middleRow) ?? segments[middleRow].Ship.transform;
            Vector3 formationOrigin = formationAnchor.position;
            float frontX = float.NegativeInfinity;
            float top = float.NegativeInfinity;
            float bottom = float.PositiveInfinity;
            float hullWidth = 0f;
            for (int row = 0; row < segments.Length; row++)
            {
                Segment segment = segments[row];
                Bounds hull = segment.Hull.bounds;
                Transform frontSlot = GetFrontSlot(escortSpawnPoints, row);
                Vector3 offset = frontSlot != null ? frontSlot.position - segment.Ship.transform.position : Vector3.zero;
                hull.center += offset;
                frontX = Mathf.Max(frontX, hull.max.x);
                top = Mathf.Max(top, hull.max.y - hull.size.y * DefenderFlagPadding);
                bottom = Mathf.Min(bottom, hull.min.y + hull.size.y * DefenderKeelPadding);
                hullWidth = Mathf.Max(hullWidth, hull.size.x);
                segment.ImpactY = segment.HeightAtWater + offset.y + hull.size.y * .32f - formationOrigin.y;
            }

            wallWidth = hullWidth * WallWidthPerHull;
            float visibleHeight = Mathf.Max(.02f, top - bottom);
            wallHeight = visibleHeight * (WallSpriteHeight / (float)(WallCrownPixel - WallBasePixel));
            wallCenter = new Vector3(frontX + hullWidth * .08f + wallWidth * .24f,
                bottom - visibleHeight * .015f + wallHeight * (.5f - WallBasePixel / (float)WallSpriteHeight),
                formationOrigin.z + (segments[0].Hull.bounds.center.z - segments[0].Ship.transform.position.z));
            wallOffset = wallCenter - formationOrigin;
        }

        private void DrawWall()
        {
            // Follow formation movement. Recoil, roll and heave are applied to the child hulls.
            Vector3 anchor = formationAnchor.position;
            wallCenter = anchor + wallOffset;
            float age = Time.time - startedAt;
            float form = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / FormSeconds));
            float flash = Mathf.Clamp01(1f - Mathf.Abs(age - FormSeconds) / .14f);
            barrier.enabled = form > 0f;
            float formingHeight = wallHeight * Mathf.Lerp(.16f, 1f, form);
            barrier.transform.position = wallCenter - Vector3.up * ((wallHeight - formingHeight) *
                (.5f - WallBasePixel / (float)WallSpriteHeight));
            SizeSprite(barrier, wallWidth * Mathf.Lerp(.72f, 1f, form), formingHeight);
            barrier.color = new Color(.93f + .07f * flash, .96f + .04f * flash, 1f,
                (.94f + .06f * flash) * form);
            DrawCracks(form);
            foreach (Segment segment in segments)
            {
                float hit = Mathf.Clamp01((segment.HitUntil - Time.time) / HitSeconds);
                DrawRipple(segment, segment.ImpactY + anchor.y, hit, form);
            }
        }

        private void BuildCracks()
        {
            const int width = WallSpriteWidth;
            const int height = WallSpriteHeight;
            var pixels = new Color32[width * height * CrackLayers];
            for (int row = 0; row < segments.Length; row++)
            {
                int y = 19 + row * 31;
                bool mirrored = row % 2 != 0;
                PaintCrack(pixels, 0, y, mirrored, new Vector2Int(0, 1), new Vector2Int(4, 5),
                    new Vector2Int(9, 7), new Vector2Int(13, 13));
                PaintCrack(pixels, 1, y, mirrored, new Vector2Int(13, 13), new Vector2Int(19, 11),
                    new Vector2Int(24, 16), new Vector2Int(29, 20));
                PaintCrack(pixels, 1, y, mirrored, new Vector2Int(9, 7), new Vector2Int(12, 3),
                    new Vector2Int(18, 0));
                PaintCrack(pixels, 2, y, mirrored, new Vector2Int(19, 11), new Vector2Int(21, 5),
                    new Vector2Int(26, 2));
                PaintCrack(pixels, 2, y, mirrored, new Vector2Int(13, 13), new Vector2Int(11, 18),
                    new Vector2Int(15, 22), new Vector2Int(12, 27));
            }

            crackTexture = CreateTexture(width, height * CrackLayers, pixels);
            cracks = new SpriteRenderer[CrackLayers];
            crackSprites = new Sprite[CrackLayers];
            for (int i = 0; i < cracks.Length; i++)
            {
                Sprite sprite = Sprite.Create(crackTexture, new Rect(0, i * height, width, height),
                    new Vector2(.5f, .5f), width, 0, SpriteMeshType.FullRect);
                crackSprites[i] = sprite;
                cracks[i] = CreateRenderer("Wall cracks", sprite, barrier, 1);
            }
        }

        private static void PaintCrack(Color32[] pixels, int layer, int baseY, bool mirrored, params Vector2Int[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                Vector2Int a = points[i - 1];
                Vector2Int b = points[i];
                int length = Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
                for (int step = 0; step <= length; step++)
                {
                    float t = step / (float)length;
                    int localX = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t));
                    int x = mirrored ? WallFaceRight - localX : WallFaceLeft + localX;
                    int y = baseY + Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                    PutCrackPixel(pixels, layer, x, y - 1, new Color32(132, 206, 244, 195));
                    PutCrackPixel(pixels, layer, x, y, new Color32(19, 50, 86, 240));
                }
            }
        }

        private static void PutCrackPixel(Color32[] pixels, int layer, int x, int y, Color32 color)
        {
            if (!SideGatePixel(x, y)) return;
            int index = (layer * WallSpriteHeight + y) * WallSpriteWidth + x;
            if (pixels[index].a < color.a) pixels[index] = color;
        }

        private void DrawCracks(float form)
        {
            // The weakest ship holds the entire linked wall together.
            float lowestHealth = 1f;
            foreach (Segment segment in segments)
                if (segment.Health != null) lowestHealth = Mathf.Min(lowestHealth, segment.Health.NormalizedHealth);

            float wanted = Mathf.InverseLerp(.94f, .08f, lowestHealth);
            crackDamage = Mathf.MoveTowards(crackDamage, wanted, Time.deltaTime * 4.5f);
            for (int i = 0; i < cracks.Length; i++)
            {
                SpriteRenderer crack = cracks[i];
                float opacity = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(crackDamage * 2.8f - i * .88f)) * form;
                crack.enabled = opacity > 0f;
                crack.transform.position = barrier.transform.position;
                crack.transform.localScale = barrier.transform.localScale;
                crack.color = new Color(1f, 1f, 1f, opacity);
            }
        }

        private void BeginFracture()
        {
            Bounds wall = barrier.bounds;
            int count = FragmentColumns * FragmentRows;
            var seeds = new Vector2[count];
            var regions = new RectInt[count];
            for (int i = 0; i < count; i++)
            {
                int column = i % FragmentColumns;
                int row = i / FragmentColumns;
                seeds[i] = new Vector2(15f + column * 9f + Mathf.Sin(i * 2.1f) * 3f,
                    14f + row * 16f + Mathf.Cos(i * 2.8f) * 4f);
            }

            int atlasWidth = WallSpriteWidth * count;
            var pieces = new Color32[atlasWidth * WallSpriteHeight];
            for (int y = WallBasePixel; y < WallCrownPixel; y++)
            for (int x = CrownLeft; x <= CrownRight; x++)
            {
                if (!SideGatePixel(x, y)) continue;
                int index = NearestFragment(seeds, new Vector2(x, y));
                RectInt region = regions[index];
                if (region.width == 0)
                    region = new RectInt(x, y, 1, 1);
                else
                    region.SetMinMax(Vector2Int.Min(region.min, new Vector2Int(x, y)),
                        Vector2Int.Max(region.max, new Vector2Int(x + 1, y + 1)));
                regions[index] = region;
                Color32 pixel = wallPixels[y * WallSpriteWidth + x];
                bool edge = NearestFragment(seeds, new Vector2(x + 1, y)) != index ||
                            NearestFragment(seeds, new Vector2(x, y + 1)) != index;
                if (edge) pixel = Color.Lerp(pixel, Crest, .55f);
                pieces[y * atlasWidth + index * WallSpriteWidth + x] = pixel;
            }

            fragmentTexture = CreateTexture(atlasWidth, WallSpriteHeight, pieces);
            float impactY = segments[brokenSegment].ImpactY + wallCenter.y - wallOffset.y;
            breakOrigin = new Vector3(wallCenter.x + wallWidth * .09f, impactY, wallCenter.z);
            fragments = new Fragment[count];
            for (int i = 0; i < count; i++)
            {
                RectInt part = regions[i];
                if (part.width <= 0 || part.height <= 0) continue;
                var rect = new Rect(i * WallSpriteWidth + part.x, part.y, part.width, part.height);
                Sprite sprite = Sprite.Create(fragmentTexture, rect, new Vector2(.5f, .5f),
                    WallSpriteWidth, 0, SpriteMeshType.FullRect);
                SpriteRenderer renderer = CreateRenderer("Wall shard", sprite, barrier, 0);
                Vector3 position = wall.min + new Vector3(
                    wall.size.x * (part.x + part.width * .5f) / WallSpriteWidth,
                    wall.size.y * (part.y + part.height * .5f) / WallSpriteHeight, 0f);
                float distance = Mathf.Abs(position.y - impactY) / Mathf.Max(wall.size.y, .01f);
                int column = i % FragmentColumns;
                float side = column == 1 ? (i / FragmentColumns % 2 == 0 ? -1f : 1f) : column - 1f;
                float upward = Mathf.Clamp((position.y - impactY) / wall.size.y, -.45f, .45f);
                renderer.transform.position = position;
                renderer.transform.localScale = barrier.transform.localScale;
                renderer.enabled = true;
                fragments[i] = new Fragment
                {
                    Renderer = renderer,
                    Sprite = sprite,
                    Position = position,
                    Drift = new Vector2(side * (.54f + .16f * (i % 4)), .32f + upward + .12f * (i % 5)),
                    Delay = distance * .24f,
                    Spin = side * (46f + (i % 5) * 17f)
                };
            }

            barrier.enabled = false;
            foreach (SpriteRenderer crack in cracks) crack.enabled = false;
            foreach (Segment segment in segments) segment.Ripple.enabled = false;
            BeginBreakBurst();
            if (segments[brokenSegment].Ship != null && segments[brokenSegment].Ship.IsDead)
                Bus<CameraShakeRequestedEvent>.Raise(new CameraShakeRequestedEvent(.115f, .23f, verticalKick: true));
        }

        private void BeginBreakBurst()
        {
            breakWave = CreateRenderer("Wall break shock", rippleSprite, barrier, 3);
            breakWave.transform.position = breakOrigin;
        }

        private static int NearestFragment(Vector2[] seeds, Vector2 point)
        {
            int nearest = 0;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < seeds.Length; i++)
            {
                float distance = (point - seeds[i]).sqrMagnitude;
                if (distance >= bestDistance) continue;
                nearest = i;
                bestDistance = distance;
            }
            return nearest;
        }

        private void DrawFracture(float progress)
        {
            foreach (Fragment fragment in fragments)
            {
                if (fragment.Renderer == null) continue;
                float t = Mathf.InverseLerp(fragment.Delay, 1f, progress);
                float thrust = 1f - (1f - t) * (1f - t);
                fragment.Renderer.transform.position = fragment.Position + new Vector3(
                    fragment.Drift.x * thrust, fragment.Drift.y * thrust - 1.03f * t * t, 0f);
                fragment.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, fragment.Spin * t);
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.33f, 1f, t));
                fragment.Renderer.color = new Color(.90f, .97f, 1f, fade);
            }

            float flash = 1f - Mathf.Clamp01(progress / .12f);
            for (int i = 0; i < cracks.Length; i++)
            {
                cracks[i].enabled = flash > 0f;
                cracks[i].transform.position = barrier.transform.position;
                cracks[i].transform.localScale = barrier.transform.localScale;
                cracks[i].color = new Color(.9f, 1f, 1f, flash);
            }

            float shock = Mathf.Clamp01(progress / .49f);
            breakWave.enabled = shock < 1f;
            breakWave.color = new Color(.73f, .94f, 1f, (1f - shock) * .98f);
            SizeSprite(breakWave, wallWidth * Mathf.Lerp(.48f, 3.1f, shock),
                wallWidth * Mathf.Lerp(.50f, 2.4f, shock));
        }


        private void DrawRipple(Segment segment, float y, float hit, float visibility)
        {
            SpriteRenderer ripple = segment.Ripple;
            ripple.enabled = hit > 0f && visibility > 0f;
            if (!ripple.enabled) return;

            ripple.transform.position = new Vector3(wallCenter.x + wallWidth * .28f,
                y, wallCenter.z);
            float expansion = Mathf.Lerp(1f, .4f, hit);
            SizeSprite(ripple, wallWidth * expansion, wallWidth * 1.4f * expansion);
            ripple.color = new Color(.86f, .96f, 1f, hit * visibility * .72f);
        }

        private void SizeSprite(SpriteRenderer renderer, float width, float height)
        {
            Vector3 parentScale = transform.lossyScale;
            Vector3 spriteSize = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(width / (spriteSize.x * Mathf.Abs(parentScale.x)),
                height / (spriteSize.y * Mathf.Abs(parentScale.y)), 1f);
        }

        private void BuildSprites()
        {
            const int width = WallSpriteWidth;
            const int height = WallSpriteHeight;
            var pixels = new Color32[width * height];
            var edgeBlue = new Color32(66, 111, 180, 184);
            var floodBlue = new Color32(65, 120, 196, 137);
            var raisedBlock = new Color32(77, 141, 207, 159);
            var mortarBlue = new Color32(52, 94, 164, 148);
            var lightBlue = new Color32(104, 163, 225, 171);
            var seamBlue = new Color32(117, 189, 242, 207);
            var crestBlue = new Color32(174, 227, 253, 238);
            var faintBlue = new Color32(104, 167, 223, 32);

            // Draw the gate as a flat side elevation. Its leading edge is the bright edge on the right.
            for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                bool left = SideGatePixel(x - 1, y);
                bool right = SideGatePixel(x + 1, y);
                bool below = SideGatePixel(x, y - 1);
                bool above = SideGatePixel(x, y + 1);
                if (!SideGatePixel(x, y))
                {
                    if (left || right || below || above) pixels[y * width + x] = faintBlue;
                    continue;
                }

                int crownY = GetCrownRow(y);
                int courseY = y < LowerJointPixel ? y - 14 :
                    y < UpperJointPixel ? y - LowerJointPixel : y - UpperJointPixel;
                Color32 color;
                // Every crown sits over the wall faces, with the same silhouette and light direction.
                if (IsCrownPixel(x, crownY))
                {
                    bool crownRight = !IsCrownPixel(x + 1, crownY);
                    bool crownTop = !IsCrownPixel(x, crownY + 1);
                    if (crownTop)
                        color = crownY >= CrownLedgeHeight ? crestBlue : seamBlue;
                    else if (crownRight)
                        color = crestBlue;
                    else if (!IsCrownPixel(x - 1, crownY) || crownY == 0)
                        color = edgeBlue;
                    else
                        color = crownY == CrownLedgeHeight - 1 ? lightBlue : raisedBlock;
                }
                else if (crownY >= CrownLedgeHeight)
                    color = mortarBlue;
                else if (x is 10 or 11 && y > 14)
                    color = x == 10 ? edgeBlue : lightBlue;
                else if (x is >= 37 and <= 39 && y > 14)
                    color = x == 39 ? crestBlue : seamBlue;
                else if (!right || !above)
                    color = seamBlue;
                else if (!left || !below)
                    color = edgeBlue;
                else if (y is >= 10 and <= 13)
                    color = y == 12 ? seamBlue : lightBlue;
                else
                {
                    int course = courseY / 10;
                    int brickY = courseY % 10;
                    int blockX = (x + (course % 2) * 7) % 14;
                    color = (course + (x + (course % 2) * 7) / 14) % 3 == 0 ? raisedBlock : floodBlue;
                    if (y >= 14 && y < 96)
                    {
                        if (brickY == 0 || blockX == 0)
                            color = mortarBlue;
                        else if (brickY == 8 && blockX is >= 2 and <= 10)
                            color = lightBlue;
                    }
                }
                pixels[y * width + x] = color;
            }
            wallPixels = pixels;
            wallTexture = CreateTexture(width, height, pixels);
            wallSprite = MakeSprite(wallTexture);
            PassiveIcon = Sprite.Create(wallTexture, new Rect(5, 73, 40, 36),
                new Vector2(.5f, .5f), 40f, 0, SpriteMeshType.FullRect);

            const int rippleSize = 25;
            var ripple = new Color32[rippleSize * rippleSize];
            for (int y = 1; y < rippleSize - 1; y++)
            for (int x = 1; x < rippleSize - 1; x++)
            {
                var offset = new Vector2((x - 12f) * 1.24f, y - 12f);
                float radius = offset.magnitude;
                if (Mathf.Abs(radius - 9.5f) < .8f && (x >= 10 || y % 5 < 3))
                    ripple[y * rippleSize + x] = new Color(.53f, .82f, 1f, .78f);
                else if (Mathf.Abs(radius - 6f) < .7f && (x > 9 || y % 4 < 2))
                    ripple[y * rippleSize + x] = Crest;
                else if (Mathf.Abs(offset.x) + Mathf.Abs(offset.y) * .75f < 2.8f)
                    ripple[y * rippleSize + x] = Crest;
            }
            rippleTexture = CreateTexture(rippleSize, rippleSize, ripple);
            rippleSprite = MakeSprite(rippleTexture);
        }

        private static bool SideGatePixel(int x, int y)
        {
            if (y < WallBasePixel || y >= WallCrownPixel) return false;
            if (y <= 8) return x is >= 14 and <= 36;
            if (y <= 11) return x is >= 9 and <= 40;
            if (y <= 14) return x is >= 8 and <= 39;
            if (IsCrownPixel(x, GetCrownRow(y))) return true;
            if (y >= WallParapetPixel) return false;
            return x is >= WallFaceLeft and <= WallFaceRight;
        }

        private static int GetCrownRow(int y)
        {
            if (y >= WallParapetPixel) return y - WallParapetPixel;
            int lowerRow = y - (LowerJointPixel - 3);
            if (lowerRow is >= 0 and < CrownHeight) return lowerRow;
            int upperRow = y - (UpperJointPixel - 3);
            return upperRow is >= 0 and < CrownHeight ? upperRow : -1;
        }

        private static bool IsCrownPixel(int x, int row)
        {
            if (row < 0 || row >= CrownHeight) return false;
            if (row < CrownLedgeHeight) return x is >= CrownLeft and <= CrownRight;

            int bevel = row >= CrownHeight - 2 ? 1 : 0;
            return (x >= CrownLeft + bevel && x <= 17 - bevel) ||
                (x >= 21 + bevel && x <= 30 - bevel) ||
                (x >= 34 + bevel && x <= CrownRight - bevel);
        }

        private static Texture2D CreateTexture(int width, int height, Color32[] pixels)
        {
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            result.SetPixels32(pixels);
            result.Apply(false, true);
            return result;
        }

        private static Sprite MakeSprite(Texture2D texture) =>
            Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
                texture.width, 0, SpriteMeshType.FullRect);

        private void OnDisable()
        {
            if (segments == null) return;
            foreach (Segment segment in segments)
            {
                if (segment.Ship != null && segment.Hit != null)
                    segment.Ship.OnHitEvent.RemoveListener(segment.Hit);
                if (segment.Receiver != null && segment.Receiver.FrontlineBulwark == this)
                    segment.Receiver.FrontlineBulwark = null;
            }
        }

        private void OnDestroy()
        {
            if (crackSprites != null)
                foreach (Sprite sprite in crackSprites) Destroy(sprite);
            if (fragments != null)
                foreach (Fragment fragment in fragments)
                    if (fragment.Sprite != null) Destroy(fragment.Sprite);
            if (crackTexture != null) Destroy(crackTexture);
            if (fragmentTexture != null) Destroy(fragmentTexture);
            if (wallSprite != null) Destroy(wallSprite);
            if (PassiveIcon != null) Destroy(PassiveIcon);
            if (rippleSprite != null) Destroy(rippleSprite);
            if (wallTexture != null) Destroy(wallTexture);
            if (rippleTexture != null) Destroy(rippleTexture);
        }
    }
}
