using System.Collections.Generic;
using UnityEngine;

namespace SB.Scripts.Projectiles
{
    internal sealed class ViolinPerformanceFade : MonoBehaviour
    {
        internal const float DefaultDuration = .48f;

        private readonly List<(SpriteRenderer Note, Color Color)> notes = new();
        private readonly List<(Mesh Mesh, List<Color32> Original, List<Color32> Output)> meshes = new();
        private float duration;
        private float elapsed;

        internal static void TakeNote(ref ViolinPerformanceFade fade, ref SpriteRenderer note, float seconds)
        {
            if (note == null || !note.enabled || note.color.a <= 0f) return;
            fade ??= Create(seconds);
            note.transform.SetParent(fade.transform, true);
            fade.notes.Add((note, note.color));
            note = null;
        }

        internal static void TakePixels(ref ViolinPerformanceFade fade, ref ViolinMusicPixels pixels, float seconds)
        {
            if (pixels == null || !pixels.HasVisiblePixels) return;
            fade ??= Create(seconds);
            Mesh mesh = pixels.DetachForFade(fade.transform);
            var colors = new List<Color32>(mesh.vertexCount);
            mesh.GetColors(colors);
            fade.meshes.Add((mesh, colors, new List<Color32>(colors)));
            pixels = null;
        }

        private static ViolinPerformanceFade Create(float seconds)
        {
            var residue = new GameObject("Violin performance fade").AddComponent<ViolinPerformanceFade>();
            residue.duration = Mathf.Max(.01f, seconds);
            return residue;
        }

        private void LateUpdate()
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            if (progress >= 1f)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            transform.localPosition = Vector3.up * (.18f * progress);
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, progress);
            foreach (var (note, color) in notes)
                if (note != null)
                    note.color = new Color(color.r, color.g, color.b, color.a * opacity);

            foreach (var (mesh, original, output) in meshes)
            {
                for (int i = 0; i < original.Count; i++)
                {
                    Color32 color = original[i];
                    color.a = (byte)Mathf.RoundToInt(color.a * opacity);
                    output[i] = color;
                }
                mesh.SetColors(output);
            }
        }

        private void OnDestroy()
        {
            foreach (var (mesh, _, _) in meshes)
                Destroy(mesh);
        }
    }
}
