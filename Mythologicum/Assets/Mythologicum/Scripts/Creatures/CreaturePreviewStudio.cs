using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mythologicum
{
    /// <summary>Draw only the sampled meshes into temporary buffers. No park camera, lights or actor are needed.</summary>
    internal sealed class CreaturePreviewStudio : IDisposable
    {
        private readonly Material material;
        private readonly CommandBuffer commands = new CommandBuffer { name = "Creature stills" };
        private readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Mesh> baked = new List<Mesh>();
        private readonly List<(Renderer source, Mesh mesh)> parts = new List<(Renderer, Mesh)>();
        private GameObject holder;
        private Bounds bounds;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        public CreaturePreviewStudio(Shader shader)
        {
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose()
        {
            commands.Release();
            Object.Destroy(material);
        }

        public Texture2D Reference(GameObject adult, out Vector2 size)
        {
            try
            {
                holder = Object.Instantiate(adult);
                holder.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, -70, 0));
                holder.transform.localScale = Vector3.one;
                Sample(holder, true);
                size = new Vector2(bounds.size.x, bounds.size.y);
                return Silhouette("Human", Vector3.forward, size);
            }
            finally { ReleaseModel(); }
        }

        public CreaturePreview Capture(CreatureWorld world, CreatureDefinition definition, int variant = 0)
        {
            Texture2D portrait = null;
            try
            {
                holder = new GameObject("Creature portrait sampling");
                var body = world.CreateVisual(holder.transform, definition, definition.VisualFor(variant), out _);
                Sample(body, false);
                var size = new Vector2(bounds.size.z, bounds.size.y);
                GetPortraitFrame(body.transform, definition, out Vector3 centre, out float diameter);
                var eye = definition.portraitCameraDirection.normalized;
                if (eye.x * eye.x + eye.z * eye.z < .0001f)
                    eye = ((definition.tags & CreatureTags.Fish) != 0
                        ? new Vector3(1f, 1.15f, .3f) : new Vector3(-.66f, .12f, .85f)).normalized;
                portrait = Render(definition.name + " portrait", eye, centre, Vector2.one * diameter, 256, 256, false);
                var silhouette = Silhouette(definition.name, Vector3.left, size);
                return new CreaturePreview(portrait, silhouette, size);
            }
            catch
            {
                if (portrait != null) Object.Destroy(portrait);
                throw;
            }
            finally { ReleaseModel(); }
        }

        private void Sample(GameObject body, bool human)
        {
            holder.hideFlags = HideFlags.HideAndDontSave;
            var animator = body.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                if (human && animator.HasState(0, ActorAnimationHashes.For("walk_forward")))
                    animator.Play(ActorAnimationHashes.For("walk_forward"), 0, .1f);
                animator.Update(0);
            }
            // Tight vertex bounds keep fins, horns and tails on the same scale as the reference.
            bool first = true;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
                {
                    mesh = new Mesh();
                    baked.Add(mesh);
                    // DrawMesh and the bounds pass both apply localToWorldMatrix.
                    // Compensate for transform scale when baking so it is applied only once.
                    skin.BakeMesh(mesh, true);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
                    mesh = filter.sharedMesh;
                else continue;
                if (mesh == null || mesh.vertexCount == 0) continue;
                parts.Add((renderer, mesh));
                if (!mesh.isReadable)
                {
                    if (first) bounds = renderer.bounds;
                    else bounds.Encapsulate(renderer.bounds);
                    first = false;
                    continue;
                }
                mesh.GetVertices(vertices);
                var matrix = renderer.localToWorldMatrix;
                foreach (var v in vertices)
                {
                    var point = matrix.MultiplyPoint3x4(v);
                    if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                    else bounds.Encapsulate(point);
                }
            }
            if (first || bounds.size.y < .001f) throw new InvalidOperationException("No visible geometry.");
        }

        private void ReleaseModel()
        {
            if (holder != null) { holder.SetActive(false); Object.Destroy(holder); }
            foreach (var mesh in baked) Object.Destroy(mesh);
            baked.Clear();
            parts.Clear();
        }

        private void GetPortraitFrame(Transform body, CreatureDefinition definition, out Vector3 centre, out float diameter)
        {
            var head = FindHead(body);
            if (definition.portraitDiameter > 0f)
            {
                centre = (head != null ? head.position : bounds.center) + body.TransformVector(definition.portraitOffset);
                diameter = definition.portraitDiameter * body.lossyScale.y;
                return;
            }
            if (head != null)
            {
                centre = head.position;
                if (head.TryGetComponent<Renderer>(out var part))
                {
                    var size = part.bounds.size;
                    diameter = Mathf.Max(size.x, size.y, size.z) * 2.12f;
                }
                else
                {
                    // A rig's head joint can sit below the jaw. Include the crown even
                    // on a tall character and avoid framing an empty neck or torso.
                    diameter = bounds.size.y * .48f;
                    centre.y = Mathf.Max(centre.y, bounds.max.y - diameter * .39f);
                }
                centre += Vector3.forward * (diameter * .045f);
                // This rig pivots at the poll. Frame the long muzzle and horn together.
                if (head.name == "def_head")
                {
                    centre.y -= diameter * .13f;
                    diameter *= 1.1f;
                }
                return;
            }
            centre = bounds.center;
            diameter = Mathf.Max(bounds.size.y, bounds.size.x, bounds.size.z) * 1.2f;
            if (definition.visualPrefab != null) return;
            // Aquatic placeholders have one continuous mesh and no separate head transform.
            if (definition.placeholderKind == CreaturePlaceholderKind.Aspidochelone)
            {
                centre = body.TransformPoint(new Vector3(0, 0, 1.65f));
                diameter = bounds.size.z * .43f;
            }
            else if (definition.placeholderKind == CreaturePlaceholderKind.Illhveli)
            {
                centre = body.TransformPoint(new Vector3(0, .03f, 1.3f));
                diameter = bounds.size.z * .55f;
            }
        }

        private static Transform FindHead(Transform body)
        {
            foreach (var part in body.GetComponentsInChildren<Transform>())
            {
                string name = part.name;
                if (name.Equals("Head", StringComparison.OrdinalIgnoreCase) || name == "Head_M_joint"
                    || name.Equals("def_head", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(" head", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(" face", StringComparison.OrdinalIgnoreCase) || name == "Mouth rim") return part;
            }
            return null;
        }

        private Texture2D Silhouette(string name, Vector3 eye, Vector2 size)
        {
            // Match the horizontal and vertical space available in the article.
            float density = Mathf.Min(384f / size.x, 216f / size.y);
            return Render(name + " silhouette", eye, bounds.center, size * 1.01f,
                Mathf.Max(1, Mathf.RoundToInt(size.x * density)), Mathf.Max(1, Mathf.RoundToInt(size.y * density)), true);
        }

        private Texture2D Render(string name, Vector3 eye, Vector3 centre, Vector2 size, int width, int height, bool silhouette)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width * 2, height * 2, 24, RenderTextureFormat.ARGB32);
            var resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                // Screen right is -Z in the side view, so all forward-facing creatures look left.
                Vector3 right = Vector3.Cross(eye, Vector3.up).normalized;
                var studioView = Matrix4x4.identity;
                studioView.SetRow(0, right);
                studioView.SetRow(1, Vector3.Cross(right, eye));
                studioView.SetRow(2, eye);
                studioView *= Matrix4x4.Translate(-centre);
                var scale = new Vector4(2 / size.x, 2 / size.y, .35f / bounds.size.magnitude, silhouette ? 1 : 0);
                commands.Clear();
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true, true, Color.clear);
                foreach (var part in parts)
                {
                    var source = part.source;
                    var materials = source.sharedMaterials;
                    source.GetPropertyBlock(props);
                    bool tinted = props.HasColor(BaseColor);
                    Color colour = tinted ? props.GetColor(BaseColor) : Color.white;
                    for (int i = 0; i < part.mesh.subMeshCount; i++)
                    {
                        var original = i < materials.Length ? materials[i] : null;
                        props.Clear();
                        props.SetMatrix("_StudioView", studioView);
                        props.SetVector("_Scale", scale);
                        bool mapped = !tinted && original != null && original.HasProperty(BaseMap);
                        props.SetTexture("_Albedo", mapped && original.GetTexture(BaseMap) != null ? original.GetTexture(BaseMap) : Texture2D.whiteTexture);
                        props.SetVector("_Albedo_ST", new Vector4(1, 1, 0, 0));
                        props.SetColor("_Tint", !tinted && original != null && original.HasProperty(BaseColor) ? original.GetColor(BaseColor) : colour);
                        if (!silhouette && original != null && original.IsKeywordEnabled("_EMISSION")
                            && original.HasProperty(EmissionMap) && original.HasProperty(EmissionColor))
                        {
                            props.SetTexture(EmissionMap, original.GetTexture(EmissionMap) ?? Texture2D.whiteTexture);
                            props.SetColor(EmissionColor, original.GetColor(EmissionColor));
                        }
                        props.SetFloat("_AlphaClip", mapped && original.IsKeywordEnabled("_ALPHATEST_ON") ? original.GetFloat("_Cutoff") : 0f);
                        commands.DrawMesh(part.mesh, source.localToWorldMatrix, material, i, 0, props);
                    }
                }
                Graphics.ExecuteCommandBuffer(commands);
                target.filterMode = FilterMode.Bilinear;
                Graphics.Blit(target, resolved);
                var image = new Texture2D(width, height, resolved.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.None)
                { name = name, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                if ((SystemInfo.copyTextureSupport & CopyTextureSupport.RTToTexture) != 0)
                {
                    image.Apply(false, true);
                    Graphics.CopyTexture(resolved, image);
                }
                else
                {
                    RenderTexture.active = resolved;
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    image.Apply(false, true);
                }
                return image;
            }
            finally
            {
                commands.Clear();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(resolved);
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
