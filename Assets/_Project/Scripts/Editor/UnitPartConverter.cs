using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // У импортированных моделей юнитов каждая вершина жёстко скиннится в одну кость.
    // Конвертер склеивает все части модели в один меш с весами костей и оставляет
    // один SkinnedMeshRenderer с общим материалом: один юнит — один draw call.
    public static class UnitPartConverter
    {
        public static void Convert(GameObject modelRoot, Material sharedMaterial, string generatedMeshesFolder)
        {
            if (AssetDatabase.IsValidFolder(generatedMeshesFolder))
            {
                AssetDatabase.DeleteAsset(generatedMeshesFolder);
            }

            SkinnedMeshRenderer[] sources = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (sources.Length == 0)
            {
                return;
            }

            // Кости и bindpose строятся в пространстве корня модели: новый рендерер ставится
            // туда же с единичным локальным трансформом, поэтому поза сохраняется.
            Transform root = modelRoot.transform;
            Matrix4x4 rootToWorld = root.localToWorldMatrix;
            List<Transform> bones = new List<Transform>();
            List<Matrix4x4> bindposes = new List<Matrix4x4>();
            Dictionary<Transform, int> boneIndices = new Dictionary<Transform, int>();
            for (int s = 0; s < sources.Length; s++)
            {
                Transform[] sourceBones = sources[s].bones;
                for (int b = 0; b < sourceBones.Length; b++)
                {
                    Transform bone = sourceBones[b];
                    if (bone == null || boneIndices.ContainsKey(bone))
                    {
                        continue;
                    }

                    boneIndices.Add(bone, bones.Count);
                    bones.Add(bone);
                    bindposes.Add(bone.worldToLocalMatrix * rootToWorld);
                }
            }

            Mesh mesh = Combine(sources, root, modelRoot.name, generatedMeshesFolder + "/" + modelRoot.name + ".asset", boneIndices);
            if (mesh == null)
            {
                return;
            }

            mesh.bindposes = bindposes.ToArray();

            GameObject meshObject = new GameObject(modelRoot.name + "Mesh");
            meshObject.transform.SetParent(root, false);
            SkinnedMeshRenderer renderer = meshObject.AddComponent<SkinnedMeshRenderer>();
            CopyRendererSettings(sources[0], renderer);
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = sharedMaterial;
            renderer.bones = bones.ToArray();
            renderer.rootBone = sources[0].rootBone;

            HashSet<GameObject> removed = new HashSet<GameObject>();
            for (int i = 0; i < sources.Length; i++)
            {
                removed.Add(sources[i].gameObject);
            }

            foreach (GameObject part in removed)
            {
                Object.DestroyImmediate(part);
            }
        }

        private static Mesh Combine(
            SkinnedMeshRenderer[] sources,
            Transform root,
            string name,
            string assetPath,
            Dictionary<Transform, int> boneIndices)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector4> tangents = new List<Vector4>();
            List<Vector2> uv = new List<Vector2>();
            List<Vector2> uv2 = new List<Vector2>();
            List<Color32> colors = new List<Color32>();
            List<BoneWeight> weights = new List<BoneWeight>();
            List<int> triangles = new List<int>();
            Matrix4x4 worldToRoot = root.worldToLocalMatrix;

            for (int s = 0; s < sources.Length; s++)
            {
                SkinnedMeshRenderer source = sources[s];
                Mesh mesh = source.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0)
                {
                    continue;
                }

                Matrix4x4 toRoot = worldToRoot * source.transform.localToWorldMatrix;
                Matrix4x4 normalMatrix = toRoot.inverse.transpose;
                int vertexBase = vertices.Count;

                Vector3[] meshVertices = mesh.vertices;
                Vector3[] meshNormals = mesh.normals;
                Vector4[] meshTangents = mesh.tangents;
                Vector2[] meshUv = mesh.uv;
                Vector2[] meshUv2 = mesh.uv2;
                Color32[] meshColors = mesh.colors32;
                BoneWeight[] meshWeights = mesh.boneWeights;
                bool hasWeights = meshWeights.Length == mesh.vertexCount;

                for (int v = 0; v < meshVertices.Length; v++)
                {
                    vertices.Add(toRoot.MultiplyPoint3x4(meshVertices[v]));

                    Vector3 normal = meshNormals.Length == mesh.vertexCount
                        ? normalMatrix.MultiplyVector(meshNormals[v]).normalized
                        : Vector3.up;
                    normals.Add(normal);

                    Vector4 tangent = meshTangents.Length == mesh.vertexCount ? meshTangents[v] : new Vector4(1f, 0f, 0f, 1f);
                    Vector3 tangentDirection = normalMatrix.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z)).normalized;
                    tangents.Add(new Vector4(tangentDirection.x, tangentDirection.y, tangentDirection.z, tangent.w));

                    uv.Add(meshUv.Length == mesh.vertexCount ? meshUv[v] : Vector2.zero);
                    uv2.Add(meshUv2.Length == mesh.vertexCount ? meshUv2[v] : Vector2.zero);
                    colors.Add(meshColors.Length == mesh.vertexCount ? meshColors[v] : new Color32(255, 255, 255, 255));

                    BoneWeight weight = hasWeights ? meshWeights[v] : new BoneWeight { weight0 = 1f, boneIndex0 = 0 };
                    weights.Add(new BoneWeight
                    {
                        weight0 = weight.weight0,
                        boneIndex0 = RemapBone(source, weight.weight0 > 0f ? weight.boneIndex0 : 0, boneIndices),
                        weight1 = weight.weight1,
                        boneIndex1 = RemapBone(source, weight.weight1 > 0f ? weight.boneIndex1 : 0, boneIndices),
                        weight2 = weight.weight2,
                        boneIndex2 = RemapBone(source, weight.weight2 > 0f ? weight.boneIndex2 : 0, boneIndices),
                        weight3 = weight.weight3,
                        boneIndex3 = RemapBone(source, weight.weight3 > 0f ? weight.boneIndex3 : 0, boneIndices)
                    });
                }

                int[] meshTriangles = mesh.triangles;
                for (int t = 0; t < meshTriangles.Length; t++)
                {
                    triangles.Add(meshTriangles[t] + vertexBase);
                }
            }

            if (vertices.Count == 0 || triangles.Count == 0)
            {
                return null;
            }

            Mesh combined = new Mesh();
            combined.name = name;
            combined.indexFormat = vertices.Count > 65535
                ? UnityEngine.Rendering.IndexFormat.UInt32
                : UnityEngine.Rendering.IndexFormat.UInt16;
            combined.SetVertices(vertices);
            combined.SetNormals(normals);
            combined.SetTangents(tangents);
            combined.SetUVs(0, uv);
            combined.SetUVs(1, uv2);
            combined.SetColors(colors);
            combined.boneWeights = weights.ToArray();
            combined.SetTriangles(triangles, 0, true);
            combined.RecalculateBounds();

            EnsureFolder(System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(combined, assetPath);
            return combined;
        }

        // Индексы костей в исходных мешах локальные; в общем меше нужен сквозной индекс кости.
        private static int RemapBone(SkinnedMeshRenderer source, int localIndex, Dictionary<Transform, int> boneIndices)
        {
            Transform bone = localIndex >= 0 && localIndex < source.bones.Length ? source.bones[localIndex] : null;
            int index;
            return bone != null && boneIndices.TryGetValue(bone, out index) ? index : 0;
        }

        private static void CopyRendererSettings(SkinnedMeshRenderer source, SkinnedMeshRenderer target)
        {
            target.enabled = source.enabled;
            target.shadowCastingMode = source.shadowCastingMode;
            target.receiveShadows = source.receiveShadows;
            target.lightProbeUsage = source.lightProbeUsage;
            target.reflectionProbeUsage = source.reflectionProbeUsage;
            target.motionVectorGenerationMode = source.motionVectorGenerationMode;
            target.renderingLayerMask = source.renderingLayerMask;
            target.rendererPriority = source.rendererPriority;
            target.staticShadowCaster = source.staticShadowCaster;
            target.updateWhenOffscreen = source.updateWhenOffscreen;
            target.skinnedMotionVectors = source.skinnedMotionVectors;
            target.quality = source.quality;
            target.sortingLayerID = source.sortingLayerID;
            target.sortingOrder = source.sortingOrder;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
