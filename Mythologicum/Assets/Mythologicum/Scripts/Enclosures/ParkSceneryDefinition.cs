using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/Park scenery", fileName = "ParkScenery")]
    public sealed class ParkSceneryDefinition : ScriptableObject
    {
        public static ParkSceneryDefinition Load() => Resources.Load<ParkSceneryDefinition>("Environment/ParkScenery");
        public GameObject[] gravestones, scarecrows;
        public Sprite gravestoneIcon, scarecrowIcon;
        public GameObject fencePanel, fencePillar;
        [Min(.1f), Tooltip("Distance between consecutive posts before scaling.")] public float panelSpan = 2;
        [Tooltip("Local X of the post built into the panel.")] public float panelPostOffset = .92f;
    }

    [Serializable] public sealed class SavedEnrichmentVisual
    {
        public Vector2Int cell;
        public string prefab;
    }

    public sealed class EnrichmentVariants
    {
        private readonly GameObject[] choices;
        private readonly Dictionary<Vector2Int,string> placed = new();
        public int Index { get; private set; }
        public int Count => choices.Length;
        public EnrichmentVariants(GameObject[] models)
        {
            choices = models == null ? Array.Empty<GameObject>() : Array.FindAll(models, m => m != null);
        }
        public void Next() { if (Count > 0) Index = (Index + 1) % Count; }
        public void Remove(Vector2Int cell) => placed.Remove(cell);
        public void Capture(List<SavedEnrichmentVisual> result)
        {
            foreach (var pair in placed) result.Add(new SavedEnrichmentVisual {cell = pair.Key, prefab = pair.Value});
        }

        // The same mesh and scale drive the ghost, construction and restored appearance.
        public void Show(Transform parent, float scale, float maxHeight, Vector2Int? cell = null, string saved = null)
        {
            var prefab = saved == null ? choices[Index] : Array.Find(choices, p => p.name == saved) ?? choices[0];
            var model = UnityEngine.Object.Instantiate(prefab, parent, false);
            float height = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size.y;
            model.transform.localScale = Vector3.one * Mathf.Min(scale, maxHeight / height);
            if (cell.HasValue) placed.Add(cell.Value, prefab.name);
        }
    }
}
