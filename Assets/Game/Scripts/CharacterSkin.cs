using System.Collections.Generic;
using UnityEngine;

namespace LastBlock
{
    // Use the lab costume as a pattern and palette. Bind in bone space so the
    // scene's initial bent arms don't become the mesh's reference axes.
    internal sealed class CharacterSkin
    {
        readonly List<Vector3> vertices = new();
        readonly List<BoneWeight> weights = new();
        readonly List<Transform> bones = new();
        readonly List<Material> palette = new();
        readonly List<List<int>> faces = new();
        readonly MeshRenderer[] debug;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh mesh;
        readonly Transform root;
        const int Sides = 10;

        public CharacterSkin(BodyPose pose)
        {
            root = pose.transform;
            debug = pose.hips.GetComponentsInChildren<MeshRenderer>(true);
            bones.AddRange(new[]{pose.hips,pose.spine,pose.head});
            for (int i=0;i<2;i++)
                bones.AddRange(new[]{pose.arms[i],pose.elbows[i],pose.hands[i],pose.thighs[i],pose.shins[i],pose.feet[i]});
            Material dark = null;
            foreach (var part in debug)
            {
                var t = part.transform;
                if (!bones.Contains(t.parent)) continue;
                var size = t.localScale;
                var center = t.localPosition;
                float waist = .86f;
                switch (part.name)
                {
                    case "Belt": dark = part.sharedMaterial; break;
                    case "Field jacket": case "Torn coat":
                        size.x *= 1.19f; size.y += .04f; waist = .69f; break;
                    case "Sleeve": size.x *= 1.25f; size.y += .045f; waist = .74f; break;
                    case "Thigh": size.x *= 1.08f; size.y += .04f; break;
                    case "Shin": size.y += .05f; waist = .69f; break;
                    case "Forearm": size.y += .075f; center.y -= .016f; waist = .64f; break;
                    case "Face": size.z += .035f; waist = .72f; break;
                    case "Claw": size.y *= 1.5f; break;
                    case "Patch": size.x *= 1.21f; size.z *= 1.08f; break;
                }
                Loft(t.parent,center,size,part.sharedMaterial,waist);
            }
            if (dark)
            {
                for (int i=-1;i<=1;i+=2)
                {
                    Loft(pose.head,new Vector3(.053f*i,.157f,.155f),new Vector3(.07f,.026f,.036f),dark,1);
                    Loft(pose.spine,new Vector3(.14f*i,.31f,.145f),new Vector3(.047f,.38f,.054f),dark,1);
                }
            }
            mesh = new Mesh { name = "Lab humanoid" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = palette.Count;
            for (int i=0;i<palette.Count;i++) mesh.SetTriangles(faces[i],i);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.ConvertAll(b=>b.worldToLocalMatrix * root.localToWorldMatrix).ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var obj = new GameObject("Skinned costume") {layer=root.gameObject.layer};
            obj.transform.SetParent(root,false);
            skin = obj.AddComponent<SkinnedMeshRenderer>();
            skin.bones = bones.ToArray();
            skin.rootBone = pose.hips;
            skin.sharedMaterials = palette.ToArray();
            skin.sharedMesh = mesh;
            skin.localBounds = new Bounds(Vector3.zero,Vector3.one*4);
            ShowDebug(false);
            vertices.Clear(); weights.Clear(); faces.Clear();
        }

        void Loft(Transform bone,Vector3 center,Vector3 size,Material material,float waist)
        {
            int index = bones.IndexOf(bone), parent = bones.IndexOf(bone.parent);
            int slot = palette.IndexOf(material);
            if (slot < 0) { slot=palette.Count; palette.Add(material); faces.Add(new List<int>()); }
            var triangles = faces[slot];
            int start = vertices.Count;
            var matrix = root.worldToLocalMatrix * bone.localToWorldMatrix;
            for (int ring=0;ring<5;ring++)
            {
                float y = ring switch { 0=>-.5f, 1=>-.36f, 2=>.19f, 3=>.37f, _=>.5f };
                float radius = ring switch { 0=>waist*.72f, 1=>waist, 2=>1, 3=>.96f, _=>.62f };
                for (int i=0;i<Sides;i++)
                {
                    float a = 2*Mathf.PI*i/Sides;
                    var p = center + Vector3.Scale(size,new Vector3(Mathf.Sin(a)*radius*.5f,y,Mathf.Cos(a)*radius*.5f));
                    vertices.Add(matrix.MultiplyPoint3x4(p));
                    float mix = parent>=0 && size.y>.25f ? .32f*Mathf.Clamp01(1-Mathf.Abs(p.y)/.1f) : 0;
                    weights.Add(new BoneWeight {boneIndex0=index,weight0=1-mix,boneIndex1=Mathf.Max(0,parent),weight1=mix});
                    int b = start+ring*Sides, j=b+i, k=b+(i+1)%Sides;
                    if (ring>0)
                    {
                        triangles.Add(j-Sides); triangles.Add(k-Sides); triangles.Add(j);
                        triangles.Add(j); triangles.Add(k-Sides); triangles.Add(k);
                    }
                    if (i>0 && i<Sides-1 && (ring==0 || ring==4))
                    {
                        triangles.Add(b); triangles.Add(ring==0?k:j); triangles.Add(ring==0?j:k);
                    }
                }
            }
        }

        public void ShowDebug(bool show)
        {
            foreach (var r in debug) if (r) r.enabled=show;
            skin.enabled=!show;
        }

        public void Dispose() => Object.Destroy(mesh);
    }
}
