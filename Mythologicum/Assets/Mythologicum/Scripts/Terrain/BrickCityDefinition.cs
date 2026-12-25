using UnityEngine;

namespace Mythologicum
{
    /// <summary>Static streetscape assets, stored independently of the original store package.</summary>
    public sealed class BrickCityDefinition : ScriptableObject
    {
        public GameObject[] houses, hedges;
        public GameObject church, tree, lamp, bench, table, chair, parasol;
        public Material[] palettes;
        public Material street, pavement;
    }
}
