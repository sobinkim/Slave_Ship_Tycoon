---
name: unity-pixel-fire-vfx
description: Create or refine pixel-art fire effects in Unity, including projectile flames, embers, and impact bursts. Use for requests such as "불 이펙트 픽셀화", "불화살 픽셀풍으로", or "픽셀 불꽃이 자연스럽게 움직이게". Preserve the animated flow of fire and keep a separate wind trail legible.
---

# Unity Pixel Fire VFX

1. Trace the effect from its prefab or skill asset to the component that animates it and the material that draws it. Identify which elements are fire, embers, impact flashes, and motion trails. Check the current camera scale and the pixel size of nearby sprites.
2. Anchor attached flames to the projectile tip and stream the lobes back along the flight direction. Choose stepped frames or continuous motion to match the project's style. For a stepped look, sample the flame shape and opacity at a fixed cadence while keeping its anchor attached to the projectile.
3. Apply pixelation selectively to fire. For procedural mesh glows, use the quad and shader recipe in [Unity mesh recipe](references/unity-mesh.md). For frame-based sprites, use Point filtering and match pixel density to the scene. Keep a thin wind trail smooth when it represents displaced air.
4. Expose flame size independently from projectile size. Pick a pixel size that reads at gameplay zoom and keep the warm core, orange body, and red or amber falloff distinct. Reuse existing materials only when their shader can isolate the fire layer.
5. Check a close-up and gameplay-scale frames in Unity. Sample flight, impact, and fade-out across multiple times. Check tip alignment, stepped edges, thin sparks, frame timing, and whether the effect finishes cleanly. When the user requests a flame-only GIF, render the actual flame on its own with a fixed tip and encode the captured frames as a loop. Report what was verified and note when an actual battle could not be observed.
