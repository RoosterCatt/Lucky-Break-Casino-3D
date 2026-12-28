using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Reads the .c3dm models written by tools/blender/c3d_export.py. The files are right-handed with z to the south;
/// Unity is left-handed, so z is turned round here: in Unity the player's side of a table is local -Z, the dealer's +Z.
/// </summary>
[ScriptedImporter(6, "c3dm")]
public sealed class C3dmImporter : ScriptedImporter
{
    private sealed class Mat { public string Name, Tex, Normal, Emissive; public Color Base, Glow; public float Metal, Rough, Reflect, UvScale, NormalStrength; public uint Flags; }
    private sealed class Chunk { public int Mat; public string Lightmap; public Vector3[] Pos, Nrm; public Vector2[] Uv, Uv2; public int[] Idx; public BoneWeight[] Bones; public List<(string Name, Vector3[] Move)> Moves; }

    public override void OnImportAsset(AssetImportContext ctx)
    {
        const string shaderPath = "Assets/Shaders/LbcSurface.shader";
        ctx.DependsOnSourceAsset(shaderPath);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        const string personPath = "Assets/Shaders/LbcPerson.shader";
        using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(ctx.assetPath)));
        string S() { int n = r.ReadUInt16(); return Encoding.UTF8.GetString(r.ReadBytes(n)); }
        Vector3 P() { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, y, -z); }
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "C3DM") { ctx.LogImportError("Not a c3dm file"); return; }
        r.ReadUInt32(); P(); P();

        var mats = new Mat[r.ReadUInt32()];
        for (int i = 0; i < mats.Length; i++)
        {
            var m = mats[i] = new Mat { Name = S() };
            m.Base = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); m.Base.a = r.ReadSingle();
            m.Metal = r.ReadSingle(); m.Rough = r.ReadSingle(); m.Glow = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m.Reflect = r.ReadSingle(); m.UvScale = r.ReadSingle(); m.NormalStrength = r.ReadSingle(); m.Flags = r.ReadUInt32();
            m.Tex = S(); m.Normal = S(); m.Emissive = S();
        }

        var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath));
        var nodes = new Transform[r.ReadUInt32()];
        for (int i = 0; i < nodes.Length; i++)
        {
            string name = S(); int parent = r.ReadInt32(); var m = new Matrix4x4();
            for (int c = 0; c < 4; c++) for (int k = 0; k < 4; k++) { float v = r.ReadSingle(); m[k, c] = (k == 2) != (c == 2) ? -v : v; }
            var t = nodes[i] = new GameObject(name).transform;
            t.SetParent(parent < 0 ? root.transform : nodes[parent], false);
            t.localPosition = m.GetColumn(3); t.localRotation = m.rotation; t.localScale = m.lossyScale;
        }

        var chunks = new Dictionary<int, List<Chunk>>(); var inOrder = new List<Chunk>();
        int count = (int)r.ReadUInt32();
        for (int i = 0; i < count; i++)
        {
            int node = r.ReadInt32(); var c = new Chunk { Mat = r.ReadInt32(), Lightmap = S() };
            int nv = (int)r.ReadUInt32(), ni = (int)r.ReadUInt32();
            c.Pos = new Vector3[nv]; c.Nrm = new Vector3[nv]; c.Uv = new Vector2[nv]; c.Uv2 = new Vector2[nv]; c.Idx = new int[ni];
            for (int k = 0; k < nv; k++) c.Pos[k] = P();
            for (int k = 0; k < nv; k++) c.Nrm[k] = P();
            for (int k = 0; k < nv; k++) c.Uv[k] = new Vector2(r.ReadSingle(), 1 - r.ReadSingle());
            for (int k = 0; k < nv; k++) c.Uv2[k] = new Vector2(r.ReadSingle(), 1 - r.ReadSingle());
            for (int k = 0; k < ni; k += 3) { c.Idx[k] = r.ReadUInt16(); c.Idx[k + 2] = r.ReadUInt16(); c.Idx[k + 1] = r.ReadUInt16(); }
            if (!chunks.TryGetValue(node, out var list)) chunks[node] = list = new List<Chunk>();
            list.Add(c); inOrder.Add(c);
        }

        // people: joints, up to four for each point, and small moves of the face (blink, smile)
        Transform[] bones = null; Matrix4x4[] bind = null;
        if (r.BaseStream.Length - r.BaseStream.Position > 4 && Encoding.ASCII.GetString(r.ReadBytes(4)) == "SKIN")
        {
            bones = new Transform[r.ReadUInt32()]; bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = nodes[r.ReadInt32()];
                for (int c = 0; c < 4; c++) for (int k = 0; k < 4; k++) { float v = r.ReadSingle(); bind[i][k, c] = (k == 2) != (c == 2) ? -v : v; }
            }
            for (int n = (int)r.ReadUInt32(); n > 0; n--)
            {
                var c = inOrder[r.ReadInt32()]; int nv = (int)r.ReadUInt32(); var ix = r.ReadBytes(nv * 4); c.Bones = new BoneWeight[nv];
                for (int k = 0; k < nv; k++) c.Bones[k] = new BoneWeight { boneIndex0 = ix[k * 4], boneIndex1 = ix[k * 4 + 1], boneIndex2 = ix[k * 4 + 2], boneIndex3 = ix[k * 4 + 3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() };
            }
            for (int n = (int)r.ReadUInt32(); n > 0; n--)
            {
                var c = inOrder[r.ReadInt32()]; string name = S(); var at = new int[r.ReadUInt32()]; var move = new Vector3[c.Pos.Length];
                for (int k = 0; k < at.Length; k++) at[k] = (int)r.ReadUInt32();
                foreach (int k in at) move[k] = P();
                (c.Moves ??= new List<(string, Vector3[])>()).Add((name, move));
            }
        }

        var made = new Dictionary<(int, string), Material>();
        Material Get(int i, string lm)
        {
            if (made.TryGetValue((i, lm), out var m)) return m;
            var a = mats[i];
            if ((a.Flags & 8) != 0)
            {
                ctx.DependsOnSourceAsset(personPath);
                m = new Material(AssetDatabase.LoadAssetAtPath<Shader>(personPath)) { name = a.Name };
                Set(m, "_BaseMap", a.Tex); Set(m, "_NormalMap", a.Normal); Set(m, "_MaskMap", a.Emissive);
                ctx.AddObjectToAsset($"mat_{i}_{lm}", m);
                return made[(i, lm)] = m;
            }
            m = new Material(shader) { name = a.Name, enableInstancing = true };
            m.SetColor("_BaseColor", new Color(a.Base.r, a.Base.g, a.Base.b, a.Base.a).gamma);
            m.SetColor("_Emission", a.Glow); m.SetFloat("_Metallic", a.Metal); m.SetFloat("_Roughness", a.Rough); m.SetFloat("_Reflect", a.Reflect);
            m.SetFloat("_UvScale", a.UvScale); m.SetFloat("_NormalStrength", a.NormalStrength); m.SetFloat("_Unlit", (a.Flags & 1) != 0 ? 1 : 0);
            Set(m, "_BaseMap", a.Tex); Set(m, "_EmissionMap", a.Emissive);
            m.SetFloat("_HasNormal", Set(m, "_NormalMap", a.Normal) ? 1 : 0); m.SetFloat("_HasLightmap", Set(m, "_Lightmap", lm) ? 1 : 0);
            // a picture may have a partner "<name>_r" that says where it shines and where it is dull
            m.SetFloat("_HasRough", !string.IsNullOrEmpty(a.Tex) && File.Exists($"Assets/Resources/textures/{a.Tex}_r.png") && Set(m, "_RoughMap", a.Tex + "_r") ? 1 : 0);
            bool clear = (a.Flags & 2) != 0 || a.Base.a < 0.99f;
            if (clear)
            {
                m.SetFloat("_Src", (float)BlendMode.SrcAlpha); m.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
                m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
                m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("DepthNormals", false);
            }
            if ((a.Flags & 4) != 0) m.SetFloat("_Cull", 0);
            ctx.AddObjectToAsset($"mat_{i}_{lm}", m);
            return made[(i, lm)] = m;
        }
        bool Set(Material m, string slot, string tex)
        {
            if (string.IsNullOrEmpty(tex)) return false;
            string path = $"Assets/Resources/textures/{tex}.png";
            ctx.DependsOnArtifact(path);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) { ctx.LogImportWarning("Picture missing: " + tex); return false; }
            m.SetTexture(slot, t); return true;
        }

        foreach (var pair in chunks)
        {
            var list = pair.Value; var mesh = new Mesh { name = nodes[pair.Key].name };
            int total = list.Sum(c => c.Pos.Length);
            mesh.indexFormat = total > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = list.SelectMany(c => c.Pos).ToArray(); mesh.normals = list.SelectMany(c => c.Nrm).ToArray();
            mesh.uv = list.SelectMany(c => c.Uv).ToArray();
            if (list.Any(c => c.Lightmap != "")) mesh.uv2 = list.SelectMany(c => c.Uv2).ToArray();
            // pieces of the same material become one submesh
            var groups = list.GroupBy(c => (c.Mat, c.Lightmap)).ToList(); mesh.subMeshCount = groups.Count;
            var start = new Dictionary<Chunk, int>(); int at = 0; foreach (var c in list) { start[c] = at; at += c.Pos.Length; }
            for (int g = 0; g < groups.Count; g++) mesh.SetTriangles(groups[g].SelectMany(c => c.Idx.Select(x => x + start[c])).ToArray(), g);
            var go = nodes[pair.Key].gameObject;
            if (bones != null && list.All(c => c.Bones != null))
            {
                mesh.boneWeights = list.SelectMany(c => c.Bones).ToArray(); mesh.bindposes = bind;
                if (list.Count == 1 && list[0].Moves != null) foreach (var (name, move) in list[0].Moves) mesh.AddBlendShapeFrame(name, 100, move, null, null);
                mesh.RecalculateBounds(); mesh.UploadMeshData(false); ctx.AddObjectToAsset("mesh_" + pair.Key, mesh);
                var k = go.AddComponent<SkinnedMeshRenderer>(); k.sharedMesh = mesh; k.bones = bones; k.rootBone = root.transform; k.localBounds = new Bounds(new Vector3(0, .9f, 0), new Vector3(1.6f, 2.2f, 1.6f));
                k.sharedMaterials = groups.Select(g => Get(g.Key.Mat, g.Key.Lightmap)).ToArray(); k.updateWhenOffscreen = false; k.skinnedMotionVectors = false;
                k.enabled = go.name == "body"; // the simpler versions "body_mid" and "body_far" wait for Person.cs
                continue;
            }
            mesh.RecalculateBounds(); mesh.UploadMeshData(false);
            ctx.AddObjectToAsset("mesh_" + pair.Key, mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = groups.Select(g => Get(g.Key.Mat, g.Key.Lightmap)).ToArray();
        }
        ctx.AddObjectToAsset("main", root); ctx.SetMainObject(root);
    }
}

/// <summary>Import settings by name: relief maps and baked light are data, not colours.</summary>
public sealed class PictureRules : AssetPostprocessor
{
    public override uint GetVersion() => 5;
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/textures/")) return;
        string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant(); var t = (TextureImporter)assetImporter;
        bool lightmap = n.Contains("_lm") || n.StartsWith("env_"), rough = n.EndsWith("_r"), relief = n.EndsWith("_n") || n.EndsWith("_nrm") || n.EndsWith("_normal") || n.EndsWith("_norm") || n.EndsWith("_nor");
        t.sRGBTexture = !lightmap && !relief && !rough; t.maxTextureSize = 4096; t.mipmapEnabled = true; t.anisoLevel = lightmap ? 1 : 8;
        t.wrapMode = lightmap ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; t.alphaIsTransparency = !lightmap && !relief && n.StartsWith("ui_");
        t.textureCompression = lightmap || relief ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
        if (n.StartsWith("person_")) { t.textureCompression = TextureImporterCompression.CompressedHQ; if (n.EndsWith("_n") || n.EndsWith("_m")) t.sRGBTexture = false; if (n.EndsWith("_c")) { t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = .4f; } }
        if (n.StartsWith("card_") || n.StartsWith("felt_") || n.StartsWith("chip_") || n.StartsWith("sym_")) t.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    private void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/audio/")) return;
        string n = Path.GetFileNameWithoutExtension(assetPath); var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings;
        bool loop = n.StartsWith("music_") || n.StartsWith("amb_");
        s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.8f;
        a.defaultSampleSettings = s;
    }
}
