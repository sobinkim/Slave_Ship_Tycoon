# Unity procedural mesh recipe

For an existing batch renderer, add a dedicated fire material and keep the existing mesh and lifecycle. The original fire-arrow implementation is a concrete example. In Slave Ship Tycoon, inspect `FireArrowRainVisual.cs`, `FireArrowRainEffects.shader`, and `FireArrowRain.asset` for the latest project values.

## Animated glows

- Draw each flame lobe, warm flash, or ember as a quad. Store its local offset from the center in UV.xy and inverse ellipse radii in UV.zw. Use vertex color for tint and the lobe's lifetime envelope.
- Mark ordinary strokes with a zero UV.zw value and pass their color through. Supply one UV entry per vertex, including every trail vertex. Keep one transparent batch where its sorting needs allow it.
- Compute the glow shape in the fragment shader. Pass interpolated world XY from the vertex shader. Snap its sample to the center of a common pixel cell. Add that displacement to the local offset so all overlapping lobes share the same grid.

```hlsl
float pixel = max(0.001, _PixelSize);
float2 snapped = (floor(worldXY / pixel) + 0.5) * pixel;
float2 sampleOffset = localOffset + (snapped - worldXY);
float coverage = saturate(1.2 - length(sampleOffset * inverseRadius) * 1.2);
float stepped = floor(coverage * 6.0 + 0.5) / 6.0;
color.a *= stepped;
```

Use this branch when the inverse radius is positive. Expand the quad by at least half the pixel size in each axis so a cell that crosses the original quad boundary can render in full. Keep blending and depth settings compatible with transparent 2D effects.

## Tuning and review

- The fire-arrow effect used a `0.044` world-unit grid and six coverage steps as starting values. Tune against sprite pixels and camera framing. If moving subpixel embers flicker away, enlarge their visible radius or reduce grid size.
- For an arrow falling diagonally, derive the flame offset from the tip and the direction opposite travel. Sample the trajectory separately for the air streak. For stepped animation, quantize the visual age used for flame shape and opacity, for example `floor(age * frameRate) / frameRate`, while reading the current tip position each frame. For continuous animation, use the current age for both.
- Compare two or more frames at the same scale. Confirm pixel cells align across overlapping lobes, the shaft stays readable, and the impact ends on the intended frame. Verify that pixelation is active on the material the game actually uses.
