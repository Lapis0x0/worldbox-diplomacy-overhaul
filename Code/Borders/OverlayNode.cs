using UnityEngine;

namespace DiplomacyOverhaul.Borders
{
    // 挂于国界贴图子节点的动态网格。Mesh、Material 与自建贴图不随节点销毁，须逐一销毁。
    internal sealed class OverlayNode
    {
        readonly string _name;
        readonly bool _ownsTexture;
        GameObject _object;
        Transform _parent;

        public Mesh Mesh { get; private set; }
        public Material Material { get; private set; }
        public MeshRenderer Renderer { get; private set; }

        public OverlayNode(string pName, bool pOwnsTexture)
        {
            _name = pName;
            _ownsTexture = pOwnsTexture;
        }

        public bool Alive => _object != null;

        public bool AttachedTo(SpriteRenderer pSource) => _object != null && _parent == pSource.transform;

        public void Hide()
        {
            if (Renderer != null && Renderer.enabled) Renderer.enabled = false;
        }

        public void Attach(SpriteRenderer pSource, Material pMaterial)
        {
            // 热重载前的程序集遗留的节点，其资源只能经组件取得。
            Transform old = pSource.transform.Find(_name);
            if (old != null && old.gameObject != _object)
            {
                Material material = old.GetComponent<MeshRenderer>().sharedMaterial;
                if (_ownsTexture) Destroy(material.mainTexture);
                Destroy(material);
                Destroy(old.GetComponent<MeshFilter>().sharedMesh);
                Destroy(old.gameObject);
            }
            Destroy(_object);
            Destroy(Mesh);
            Destroy(Material);

            _object = new GameObject(_name) { layer = pSource.gameObject.layer };
            _parent = pSource.transform;
            _object.transform.SetParent(_parent, false);
            _object.transform.localPosition = Vector3.zero;
            _object.transform.localRotation = Quaternion.identity;
            _object.transform.localScale = Vector3.one;
            Mesh = new Mesh { name = _name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            Mesh.MarkDynamic();
            _object.AddComponent<MeshFilter>().sharedMesh = Mesh;
            Renderer = _object.AddComponent<MeshRenderer>();
            Material = pMaterial;
            Renderer.sharedMaterial = Material;
            Renderer.enabled = false;
        }

        static void Destroy(Object pObject)
        {
            if (pObject != null) Object.Destroy(pObject);
        }
    }
}
