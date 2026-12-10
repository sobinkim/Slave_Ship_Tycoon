using UnityEngine;

namespace SB.Scripts.Commander
{
    internal sealed class FrostScreenBorder
    {
        private static readonly int FrostBorderId = Shader.PropertyToID("_FrostBorder");
        private readonly Camera camera;
        private readonly FrostSkillData data;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly MaterialPropertyBlock properties = new();

        internal MeshRenderer Renderer { get; }

        internal FrostScreenBorder(Transform owner, Camera camera, FrostSkillData data)
        {
            this.camera = camera;
            this.data = data;

            var visual = new GameObject("Frost Screen Border") { layer = camera.gameObject.layer };
            visual.transform.SetParent(owner, false);
            mesh = new Mesh
            {
                name = "Frost Screen Border",
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f),
                    new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(data.FrostBorderShader);
            Renderer = visual.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial = material;
            Renderer.sortingLayerName = "Projectile";
            Renderer.sortingOrder = 3720;
        }

        internal void Draw(float time, float opacity)
        {
            if (camera == null) return;
            Renderer.enabled = opacity > 0f;
            if (!Renderer.enabled) return;

            Rect view = data.BattleViewport;
            float distance = camera.nearClipPlane + 0.5f;
            float worldHeight = camera.orthographic ? 2f * camera.orthographicSize
                : 2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * distance;
            float width = worldHeight * camera.aspect * view.width;
            float height = worldHeight * view.height;
            Transform transform = Renderer.transform;
            transform.SetPositionAndRotation(
                camera.ViewportToWorldPoint(new Vector3(view.center.x, view.center.y, distance)), camera.transform.rotation);
            transform.localScale = new Vector3(width, height, 1f);

            properties.SetVector(FrostBorderId, new Vector4(opacity * data.BorderOpacity, time,
                width / Mathf.Max(0.001f, height), 0f));
            Renderer.SetPropertyBlock(properties);
        }

        internal void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
