using System;
using UnityEngine;
using UnityEngine.Rendering;
namespace Mythologicum
{
    /// <summary>Build-included transparent variants, shared by tank walls, attractions and tunnel previews.</summary>
    internal static class AquariumMaterials
    {
        // Glass must be drawn before the water overlay, independent of renderer bounds/camera distance.
        internal const int GlassQueue = (int)RenderQueue.Transparent - 10;
        internal const int WaterQueue = (int)RenderQueue.Transparent;
        private static Material Template(string name)
        {
            var template = Resources.Load<Material>("Buildings/" + name);
            if (template == null) throw new InvalidOperationException("Missing aquarium material: " + name);
            return template;
        }
        internal static Material Glass(string name, Color color, bool twoSided = true)
        {
            var material = new Material(Template("AquariumGlass")) { name = name, color = color, renderQueue = GlassQueue };
            material.SetFloat("_Cull", (float)(twoSided ? CullMode.Off : CullMode.Back));
            return material;
        }
        internal static Material Water(string name, Material source, Color color)
        {
            var material = new Material(source != null ? source : Template("AquariumWater"))
                { name = name, color = color, renderQueue = WaterQueue };
            material.SetOverrideTag("RenderType", "Transparent");
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return material;
        }
    }
}
