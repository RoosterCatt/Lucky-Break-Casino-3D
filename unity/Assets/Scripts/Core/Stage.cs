using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lbc
{
    /// <summary>The building, the light, the cameras and the picture effects.</summary>
    public static class Stage
    {
        public static Camera Cam, UiCam; public static GameObject Hall; private static readonly List<GameObject> _ceil = new List<GameObject>(); private static Camera _mirror; private static RenderTexture _mirrorTex; private static Transform _lights;
        private static Light _key; public static bool Mirrors = true; public static float Brightness = 1; /* brighter neon turns white in the picture */ private const float GlowCap = 2.2f; private static ColorAdjustments _grade;
        /// <summary>Everything that can move or be owned is lit by the lamps; the building has its light baked in and only gets the table lamps.</summary>
        public const uint RoomLayer = 1u, BakedLayer = 2u;

        public static void Build()
        {
            Hall = Kit.Model("hall", null); Dress(Hall);
            // without this the engine mirrors its own blue-grey sky in everything at the edge of a room
            var none = new Cubemap(4, TextureFormat.RGBA32, false); for (int i = 0; i < 6; i++) none.SetPixels(new Color[16], (CubemapFace)i); none.Apply(); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = none;
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.62f, .47f, .33f); RenderSettings.ambientEquatorColor = new Color(.44f, .33f, .25f); RenderSettings.ambientGroundColor = new Color(.24f, .15f, .12f);
            _lights = new GameObject("Lights").transform;
            Lamps(_lights, World.Lights);
            var k = new GameObject("TableLight"); _key = k.AddComponent<Light>(); _key.type = LightType.Spot; _key.color = new Color(1, .87f, .68f); _key.range = 6; _key.spotAngle = 92; _key.innerSpotAngle = 50; _key.shadows = LightShadows.Soft; _key.shadowStrength = .85f; var kd = k.AddComponent<UniversalAdditionalLightData>(); kd.renderingLayers = RoomLayer | BakedLayer; _key.enabled = false;

            var c = new GameObject("Camera"); Cam = c.AddComponent<Camera>(); c.AddComponent<AudioListener>(); Cam.nearClipPlane = .04f; Cam.farClipPlane = 90; Cam.backgroundColor = new Color(.012f, .01f, .012f); Cam.clearFlags = CameraClearFlags.SolidColor; Cam.cullingMask = ~((1 << 5) | (1 << Pad.Layer) | (1 << Person.SelfLayer)); Cam.allowHDR = true;
            var d = c.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; d.renderShadows = true; d.dithering = true;
            /* only for test pictures */ var u = new GameObject("UiCamera"); u.transform.position = new Vector3(0, 300, 0); UiCam = u.AddComponent<Camera>(); UiCam.cullingMask = 1 << 5; UiCam.clearFlags = CameraClearFlags.SolidColor; UiCam.enabled = false; UiCam.orthographic = true; UiCam.nearClipPlane = .1f; UiCam.farClipPlane = 20; var ud = u.AddComponent<UniversalAdditionalCameraData>(); Plain(ud);

            var v = new GameObject("Look").AddComponent<Volume>(); v.isGlobal = true; var p = ScriptableObject.CreateInstance<VolumeProfile>(); v.sharedProfile = p;
            var tone = p.Add<Tonemapping>(true); tone.mode.value = TonemappingMode.Neutral; var bloom = p.Add<Bloom>(true); bloom.threshold.value = 1.1f; bloom.intensity.value = .55f; bloom.scatter.value = .62f; bloom.highQualityFiltering.value = true; var vig = p.Add<Vignette>(true); vig.intensity.value = .24f; vig.smoothness.value = .5f;
            _grade = p.Add<ColorAdjustments>(true); _grade.contrast.value = 8; _grade.saturation.value = 6; _grade.postExposure.value = .38f;

            var m = new GameObject("Mirror"); _mirror = m.AddComponent<Camera>(); _mirror.enabled = false; _mirror.cullingMask = Cam.cullingMask & ~(1 << Person.FarLayer) | 1 << Person.SelfLayer; _mirror.clearFlags = CameraClearFlags.SolidColor; _mirror.backgroundColor = Color.black; _mirror.allowMSAA = false; _mirror.depth = -5; var md = m.AddComponent<UniversalAdditionalCameraData>(); Plain(md); md.requiresDepthOption = CameraOverrideOption.Off;
            RenderPipelineManager.beginCameraRendering += (ctx, cam) => { if (cam == _mirror) GL.invertCulling = true; }; RenderPipelineManager.endCameraRendering += (ctx, cam) => { if (cam == _mirror) { GL.invertCulling = false; _mirrorTex.GenerateMips(); } };
            Shader.SetGlobalFloat("_LbcMirrorOn", 0);
            // One cube picture of each room for shine and soft light. The engine's own reflection probes stay empty in this game, so the
            // pictures are taken here and read by Shaders/LbcRooms.hlsl.
            int n = Mathf.Min(World.Zones.Length, 16); _rooms = new RenderTexture(RoomSize, RoomSize, 0, RenderTextureFormat.ARGBHalf) { name = "rooms", dimension = TextureDimension.CubeArray, volumeDepth = 6 * 16, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear }; _rooms.Create();
            _roomShot = new RenderTexture(RoomSize, RoomSize, 24, RenderTextureFormat.ARGBHalf) { name = "room", dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false }; _roomShot.Create();
            _roomEye = new GameObject("Room eye").AddComponent<Camera>(); _roomEye.enabled = false; _roomEye.cullingMask = Cam.cullingMask; _roomEye.clearFlags = CameraClearFlags.SolidColor; _roomEye.backgroundColor = Color.black; _roomEye.nearClipPlane = .1f; _roomEye.farClipPlane = 60; var rd = _roomEye.gameObject.AddComponent<UniversalAdditionalCameraData>(); Plain(rd);
            Vector4[] min = new Vector4[16], max = new Vector4[16], eyes = new Vector4[16]; _eyes = eyes; _min = min; _max = max;
            for (int i = 0; i < n; i++) Room(i, World.Zones[i]);
            Rooms(); Shader.SetGlobalTexture("_LbcRooms", _rooms); Shader.SetGlobalFloat("_LbcRoomMips", Mathf.Log(RoomSize, 2)); Shader.SetGlobalVector("_LbcAmbient", new Vector4(.5f, 2, 0, 0)); Shader.SetGlobalFloat("_LbcRoomCount", 0); _roomCount = _houseRooms = n;
        }
        private static Vector4[] _min, _max; private static int _houseRooms; private static void Rooms() { Shader.SetGlobalVectorArray("_LbcRoomMin", _min); Shader.SetGlobalVectorArray("_LbcRoomMax", _max); Shader.SetGlobalVectorArray("_LbcRoomEye", _eyes); }
        /// <summary>The rooms of an upper floor take the places behind those of the hall. Their pictures come one side a frame (DirectX 12: all in the next frame).</summary>
        internal static void FloorRooms(Zone[] zones) { int n = Mathf.Min(zones.Length, 16 - _houseRooms); for (int i = 0; i < n; i++) Room(_houseRooms + i, zones[i]); _roomCount = _houseRooms + n; _roomsLeft = 6 * n; Rooms(); }
        internal static bool RoomsReady => _roomsLeft <= 0;
        private static void Room(int i, Zone z)
        {
            var min = _min; var max = _max; var eyes = _eyes; min[i] = new Vector3(z.Area.xMin - .8f, -.8f, z.Area.yMin - .8f); max[i] = new Vector3(z.Area.xMax + .8f, z.ceiling + .8f, z.Area.yMax + .8f); eyes[i] = new Vector3(z.Area.center.x, 1.9f, z.Area.center.y);
        }
        /// <summary>The lamps that light people and furniture. The house itself has its light baked in.</summary>
        internal static void Lamps(Transform under, RoomLight[] all)
        {
            foreach (var l in all)
            {
                if (l.pos == null || l.pos.Length < 3) continue; var go = new GameObject("lamp"); go.transform.SetParent(under); go.transform.position = new Vector3(l.pos[0], l.pos[1], -l.pos[2]); var li = go.AddComponent<Light>(); bool spot = l.dir != null && l.dir.Length == 3 && l.angle > 0 && l.angle < 170; li.type = spot ? LightType.Spot : LightType.Point; if (spot) { go.transform.rotation = Quaternion.LookRotation(new Vector3(l.dir[0], l.dir[1], -l.dir[2])); li.spotAngle = l.angle; li.innerSpotAngle = l.angle * .55f; }
                li.color = new Color(l.color[0], l.color[1], l.color[2]).gamma; li.intensity = Mathf.Clamp(l.intensity / 8f, .1f, 12); li.range = 7; li.shadows = LightShadows.None; go.AddComponent<UniversalAdditionalLightData>().renderingLayers = RoomLayer;
            }
        }
        /// <summary>A building with baked light: which lamps touch it, no glare.</summary>
        internal static void Dress(GameObject house) { foreach (var r in house.GetComponentsInChildren<Renderer>()) { r.renderingLayerMask = BakedLayer; r.shadowCastingMode = ShadowCastingMode.Off; if (r.name.StartsWith("ceil_")) _ceil.Add(r.gameObject); foreach (var glass in r.sharedMaterials) if (glass != null && glass.HasProperty("_Emission")) { var e = glass.GetColor("_Emission"); float peak = e.maxColorComponent; if (peak > GlowCap) glass.SetColor("_Emission", new Color(e.r * GlowCap / peak, e.g * GlowCap / peak, e.b * GlowCap / peak, e.a)); } } }
        internal static Transform LampRoot => _lights;
        private const int RoomSize = 128; private static RenderTexture _rooms, _roomShot; private static Camera _roomEye; private static Vector4[] _eyes; private static int _roomCount, _roomsLeft;
        /// <summary>Takes the pictures used for shine. Call again when the furniture changes: then one side of one room a frame, so that nothing stops.
        /// With DirectX 12 all in the next frame: spread over many frames, the graphics card failed shortly after the last one (nvlddmkm 153, now and then a frozen game). See docs\playtest-2.md.</summary>
        /// <summary>For cameras that paint a felt, a screen or a mirror: no corner shadows, no afterwork. They cost several hundred MB and a few ms with every picture.</summary>
        public static void Plain(UniversalAdditionalCameraData d) { d.renderPostProcessing = false; d.renderShadows = false; d.requiresDepthOption = CameraOverrideOption.Off; d.requiresColorOption = CameraOverrideOption.Off; if (UniversalRenderPipeline.asset.rendererDataList.Length > 1) d.SetRenderer(1); }
        public static void RefreshProbes() { _roomsLeft = _roomCount * 6; if (!GameRoot.Ready || GameRoot.ShotTarget != null) while (_roomsLeft > 0) RoomShot(); }
        private static void AllRooms() { int n = _roomsLeft; var w = System.Diagnostics.Stopwatch.StartNew(); while (_roomsLeft > 0) RoomShot(); if (GameRoot.Testing) Debug.Log($"SOAK COST {n} room photos {w.Elapsed.TotalMilliseconds:0.0} ms, the frame before {Time.unscaledDeltaTime * 1000:0} ms"); }
        private static void RoomShot()
        {
            int i = _roomCount * 6 - _roomsLeft--, room = i / 6, side = i % 6; _roomEye.transform.position = _eyes[room]; _roomEye.RenderToCubemap(_roomShot, 1 << side); if (side < 5) return;
            _roomShot.GenerateMips(); for (int f = 0; f < 6; f++) for (int m = 0; m < _rooms.mipmapCount; m++) Graphics.CopyTexture(_roomShot, f, m, _rooms, room * 6 + f, m); if (room == _roomCount - 1) Shader.SetGlobalFloat("_LbcRoomCount", _roomCount);
        }
        /// <summary>False while somebody looks into the house from above.</summary>
        public static bool CeilingShown { get; private set; } = true; public static void ShowCeiling(bool on) { CeilingShown = on; _ceil.RemoveAll(g => g == null); foreach (var g in _ceil) g.SetActive(on); }
        public static void SetBrightness(float v) { Brightness = v; if (_grade != null) _grade.postExposure.value = .38f + (v - 1) * 1.6f; }

        /// <summary>The lamp over the table in use, the one light with real shadows.</summary>
        public static void KeyLight(Vector3? at, float height = 2.7f, float power = 5.5f) { if (_key == null) return; _key.enabled = at.HasValue; var kp = at ?? Vector3.zero; Shader.SetGlobalVector("_LbcKey", new Vector4(kp.x, kp.y + height, kp.z, at.HasValue ? _key.range : -1)); if (at.HasValue) { _key.transform.position = at.Value + Vector3.up * height; _key.transform.rotation = Quaternion.Euler(90, 0, 0); _key.intensity = power; }
            if (_dimmed != null) { _dimmed.enabled = true; _dimmed = null; } if (!at.HasValue || _lights == null) return; /* the lamp that hangs over this table makes room for the one with shadows: both together bleach the felt */
            foreach (var l in _lights.GetComponentsInChildren<Light>()) { var d = l.transform.position - at.Value; if (d.x * d.x + d.z * d.z < 1.2f && d.y > 1 && d.y < 3) { _dimmed = l; l.enabled = false; _key.intensity = power * .5f; break; } } }
        private static Light _dimmed;

        public static void LateTick()
        {
            if (_roomsLeft > 0) { if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D12) AllRooms(); else RoomShot(); }
            bool on = Mirrors && Cam.transform.position.y < 4.5f; Shader.SetGlobalFloat("_LbcMirrorOn", on ? 1 : 0); _mirror.enabled = on; if (!on) return; int w = Mathf.Max(64, Cam.pixelWidth / 2), h = Mathf.Max(64, Cam.pixelHeight / 2);
            if (_mirrorTex == null || _mirrorTex.width != w || _mirrorTex.height != h) { if (_mirrorTex != null) _mirrorTex.Release(); _mirrorTex = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; _mirrorTex.Create(); _mirror.targetTexture = _mirrorTex; Shader.SetGlobalTexture("_LbcMirror", _mirrorTex); }
            var flip = Matrix4x4.Scale(new Vector3(1, -1, 1)); _mirror.fieldOfView = Cam.fieldOfView; _mirror.aspect = Cam.aspect; _mirror.nearClipPlane = Cam.nearClipPlane; _mirror.farClipPlane = 40; _mirror.projectionMatrix = Cam.projectionMatrix; var p = Cam.transform.position; _mirror.transform.position = new Vector3(p.x, -p.y, p.z); _mirror.worldToCameraMatrix = Cam.worldToCameraMatrix * flip;
        }
    }
}
