using System;
using UnityEngine;

namespace DiggerPC
{
    [Serializable]
    public sealed class CatSection
    {
        public string name;
        public Mesh mesh;
        public string[] materials;
    }

    public sealed class CatGeometry : ScriptableObject
    {
        [SerializeField] CatSection[] sections;
        public CatSection[] Sections => sections;
        public void SetSections(CatSection[] values) { sections=values; }
    }
}
