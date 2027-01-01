using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lbc
{
    /// <summary>
    /// One and the same person in every set of clothes. Each finished person of the game brings the clothes together with an own face, so a change of clothes was a change of
    /// the person. Here the face, neck and hair of one of them sit on the body of another, and the hands take the colour of that skin.
    /// </summary>
    public sealed partial class Person
    {
        private sealed class Cut { public Mesh Mesh; public int[] Head, Rest; public Vector3[] Pos; public Matrix4x4 HeadBind; public Color Skin; public float Low; public Material Mat; public int Bone; }
        private static readonly Dictionary<string, Cut> _cuts = new Dictionary<string, Cut>(); private static readonly Dictionary<string, Mesh> _heads = new Dictionary<string, Mesh>(), _trunks = new Dictionary<string, Mesh>();
        private SkinnedMeshRenderer _face2; private Material _faceMat; private int _blink2 = -1, _grin2 = -1; private string _faceOf;
        /// <summary>Always the near body: for the figure of the player in a mirror.</summary>
        public bool Close;
        private static Color[] Pixels(Texture t, int size) { var a = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear); Graphics.Blit(t, a); var was = RenderTexture.active; RenderTexture.active = a; var x = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true); x.ReadPixels(new Rect(0, 0, size, size), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(a); var p = x.GetPixels(); UnityEngine.Object.Destroy(x); return p; }
        /// <summary>Which triangles are face, neck and hair: seen in the dye mask (alpha = skin, blue = hair) and in the bones.</summary>
        private static Cut CutOf(string model, SkinnedMeshRenderer r)
        {
            if (_cuts.TryGetValue(model, out var c)) return c; const int size = 512; var m = r.sharedMesh; var mat = r.sharedMaterial; var mask = Pixels(mat.GetTexture("_MaskMap"), size); var col = Pixels(mat.GetTexture("_BaseMap"), size); var pos = m.vertices; var uv = m.uv; var bw = m.boneWeights; var bones = r.bones; int B(string n) => Array.FindIndex(bones, b => b != null && b.name == n);
            int head = B("head"), hl = B("hand_l"), hr = B("hand_r"); var arms = new HashSet<int>(new[] { "arm_l", "arm_r", "forearm_l", "forearm_r", "hand_l", "hand_r" }.Select(B)); var to = m.bindposes[head]; float On(int v, Func<int, bool> of) { var w = bw[v]; return (of(w.boneIndex0) ? w.weight0 : 0) + (of(w.boneIndex1) ? w.weight1 : 0) + (of(w.boneIndex2) ? w.weight2 : 0) + (of(w.boneIndex3) ? w.weight3 : 0); }
            float[] h = new float[pos.Length], a = new float[pos.Length], hand = new float[pos.Length]; for (int i = 0; i < pos.Length; i++) { h[i] = On(i, b => b == head); a[i] = On(i, b => arms.Contains(b)); hand[i] = On(i, b => b == hl || b == hr); }
            var t = m.triangles; List<int> up = new List<int>(), rest = new List<int>(); Color sum = Color.clear; int n = 0; float low = 0; for (int i = 0; i < t.Length; i += 3)
            {
                int x = t[i], y = t[i + 1], z = t[i + 2]; var q = (uv[x] + uv[y] + uv[z]) / 3; int px = Mathf.Clamp((int)(Mathf.Repeat(q.x, 1) * size), 0, size - 1) + size * Mathf.Clamp((int)(Mathf.Repeat(q.y, 1) * size), 0, size - 1); var k = mask[px]; bool skin = k.a > .5f; float mid = to.MultiplyPoint3x4((pos[x] + pos[y] + pos[z]) / 3).y; if (skin && hand[x] > .8f) { sum += col[px]; n++; }
                bool mine = h[x] + h[y] + h[z] > 1.8f && k.r + k.g < .5f || (skin || k.b > .5f) && a[x] + a[y] + a[z] < .9f && mid > -.3f; if (mine && skin) low = Mathf.Min(low, mid); var l = mine ? up : rest; l.Add(x); l.Add(y); l.Add(z);
            }
            return _cuts[model] = new Cut { Mesh = m, Head = up.ToArray(), Rest = rest.ToArray(), Pos = pos, HeadBind = to, Skin = n > 0 ? sum / n : Color.white, Low = low, Mat = mat, Bone = head };
        }
        /// <summary>Gives this body the face of another person of the game. hat = the hair makes room for a hat of this shape: half width, half depth and height above the joint of the head.</summary>
        public void FaceOf(string model, string hat = "", (float y, float x, float z)[] shape = null, float mid = 0)
        {
            if (_body == null) return; string mine = Go.name; var c = CutOf(mine, _body[0].sharedMesh.name.EndsWith(" trunk") ? null : _body[0]); if (!_cuts.TryGetValue(model, out var d)) { var p = Make(model, null, new Vector3(0, -60, 0), 0, 1); d = CutOf(model, p._body[0]); d.Mat = new Material(d.Mat); p.Remove(); }
            if (_face2 == null)
            {
                if (!_trunks.TryGetValue(mine, out var trunk)) { trunk = UnityEngine.Object.Instantiate(c.Mesh); trunk.name = mine + " trunk"; trunk.triangles = c.Rest; _trunks[mine] = trunk; } _body[0].sharedMesh = trunk; var g = new GameObject("face"); g.transform.SetParent(_body[0].transform.parent, false); g.transform.localPosition = _body[0].transform.localPosition; g.transform.localRotation = _body[0].transform.localRotation; g.transform.localScale = _body[0].transform.localScale; g.layer = _body[0].gameObject.layer;
                _face2 = g.AddComponent<SkinnedMeshRenderer>(); _face2.quality = SkinQuality.Bone4; _face2.bones = _body[0].bones; _face2.rootBone = _body[0].rootBone; _face2.localBounds = _body[0].localBounds; _faceMat = new Material(d.Mat) { name = "face" }; _faceMat.SetColor("_TintSkin", Color.white); _face2.sharedMaterial = _faceMat; Color s = d.Skin, o = c.Skin; _own.SetColor("_TintSkin", new Color(s.r / Mathf.Max(.02f, o.r), s.g / Mathf.Max(.02f, o.g), s.b / Mathf.Max(.02f, o.b)).gamma); Close = true;
            }
            float k = Grown(c, d); _size = 1; _b[0].parent.localScale = Vector3.one * k; Grow = 1 / k;
            string key = model + " " + mine + " " + hat; if (_faceOf == key) return; _faceOf = key; if (!_heads.TryGetValue(key, out var mesh))
            {
                // at rest the joints of both heads lie on each other; every bone moves the face as it moves the own body
                mesh = UnityEngine.Object.Instantiate(d.Mesh); mesh.name = key; mesh.triangles = d.Head; var by = c.HeadBind.inverse * Matrix4x4.Scale(Vector3.one / Grown(c, d)) * d.HeadBind; var bind = c.Mesh.bindposes; for (int i = 0; i < bind.Length; i++) bind[i] = bind[i] * by; mesh.bindposes = bind; if (shape != null) Press(mesh, d, shape, mid); _heads[key] = mesh;
            }
            _face2.sharedMesh = mesh; _blink2 = mesh.GetBlendShapeIndex("blink"); _grin2 = mesh.GetBlendShapeIndex("smile");
        }
        /// <summary>The size of a thing on the head of this body.</summary>
        public float Grow { get; private set; } = 1; private static float Grown(Cut own, Cut face) => face.HeadBind.inverse.m13 / own.HeadBind.inverse.m13;
        /// <summary>Hair and skull under a hat stay inside it.</summary>
        private static void Press(Mesh mesh, Cut d, (float y, float x, float z)[] shape, float mid)
        {
            var back = d.HeadBind.inverse; var pos = (Vector3[])d.Pos.Clone(); foreach (int i in new HashSet<int>(d.Head)) { var q = d.HeadBind.MultiplyPoint3x4(pos[i]); if (q.y < shape[0].y - .004f) continue; float z = q.z - mid, r = Mathf.Sqrt(q.x * q.x / (shape[0].x * shape[0].x) + z * z / (shape[0].z * shape[0].z)); if (r > .95f) { q.x *= .95f / r; z *= .95f / r; r = .95f; }
                float top = shape[0].y; for (int k = 1; k < shape.Length; k++) { float r0 = shape[k - 1].x / shape[0].x, r1 = shape[k].x / shape[0].x; if (r1 >= r) top = shape[k].y; else if (r0 >= r) top = Mathf.Lerp(shape[k - 1].y, shape[k].y, (r0 - r) / Mathf.Max(1e-4f, r0 - r1)); } q.y = Mathf.Min(q.y, top - .006f); pos[i] = back.MultiplyPoint3x4(new Vector3(q.x, q.y, z + mid)); } mesh.vertices = pos;
        }
        public void FaceHair(Color c) { if (_faceMat != null) _faceMat.SetColor("_TintHair", c); }
        public void HairTo(Color c) { if (_own != null) _own.SetColor("_TintHair", c); FaceHair(c); }
        private void Face2() { if (_face2 == null) return; if (_blink2 >= 0) _face2.SetBlendShapeWeight(_blink2, _body[0].GetBlendShapeWeight(_blink)); if (_grin2 >= 0) _face2.SetBlendShapeWeight(_grin2, _smile); }
    }
}
