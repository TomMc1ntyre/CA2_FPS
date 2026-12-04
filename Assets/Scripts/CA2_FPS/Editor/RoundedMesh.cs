using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// CA2 editor tool: generates box meshes with rounded edges and corners (cartoon look).
// Each size is generated once and saved in Assets/_Project/Meshes so scenes and Prefabs can use it.
public static class RoundedMesh
{
    const string Dir = "Assets/_Project/Meshes";
    static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

    public static void ClearCache() { Cache.Clear(); }

    public static Mesh Box(Vector3 size, float radius, int segments = 5)
    {
        radius = Mathf.Min(radius, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.5f * 0.999f);
        string key = string.Format("RBox_{0:0.###}x{1:0.###}x{2:0.###}_r{3:0.###}", size.x, size.y, size.z, radius).Replace('.', 'p');
        if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        string path = Dir + "/" + key + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) { Cache[key] = existing; return existing; }

        Vector3 half = size * 0.5f;
        Vector3 inner = half - Vector3.one * radius;

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // the 6 faces: axis index and sign
        for (int axis = 0; axis < 3; axis++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int u = (axis + 1) % 3, w = (axis + 2) % 3;
                float[] uc = Coords(half[u], radius, segments);
                float[] wc = Coords(half[w], radius, segments);
                int start = verts.Count;

                for (int i = 0; i < uc.Length; i++)
                {
                    for (int j = 0; j < wc.Length; j++)
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = half[axis] * sign;
                        p[u] = uc[i];
                        p[w] = wc[j];

                        // push the point onto the rounded surface around the inner box
                        Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                        Vector3 d = p - c;
                        Vector3 n = d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.zero;
                        if (n == Vector3.zero) { n[axis] = sign; }
                        verts.Add(c + n * radius);
                        normals.Add(n);
                        uvs.Add(new Vector2((float)i / (uc.Length - 1), (float)j / (wc.Length - 1)));
                    }
                }

                Vector3 faceNormal = Vector3.zero;
                faceNormal[axis] = sign;
                for (int i = 0; i < uc.Length - 1; i++)
                {
                    for (int j = 0; j < wc.Length - 1; j++)
                    {
                        int a = start + i * wc.Length + j;
                        int b = a + wc.Length;
                        int c2 = b + 1;
                        int d2 = a + 1;
                        AddTri(tris, verts, faceNormal, a, b, c2);
                        AddTri(tris, verts, faceNormal, a, c2, d2);
                    }
                }
            }
        }

        var mesh = new Mesh { name = key };
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        Directory.CreateDirectory(Dir);
        AssetDatabase.CreateAsset(mesh, path);
        Cache[key] = mesh;
        return mesh;
    }

    // grid coordinates along one axis: flat in the middle, packed tightly around the rounded edges
    static float[] Coords(float half, float radius, int segments)
    {
        var list = new List<float>();
        float innerHalf = half - radius;
        for (int i = segments; i >= 0; i--) list.Add(-(innerHalf + radius * Mathf.Sin(Mathf.PI * 0.5f * i / segments)));
        for (int i = 0; i <= segments; i++)
        {
            float v = innerHalf + radius * Mathf.Sin(Mathf.PI * 0.5f * i / segments);
            if (i == 0 && innerHalf <= 0.0001f) continue;   // avoid a duplicate at the centre
            list.Add(v);
        }
        return list.ToArray();
    }

    static void AddTri(List<int> tris, List<Vector3> verts, Vector3 faceNormal, int a, int b, int c)
    {
        Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
        if (Vector3.Dot(cross, faceNormal) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }
}
