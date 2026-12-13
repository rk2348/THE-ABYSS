using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using DeepSea;

// キービジュアル撮影用の一時スクリプト（コミットしない）
// F12: 4K撮影 / U: UI表示切替 / P: 一時停止 / T: スロー / V: 外からの撮影カメラ切替 / G: サメを呼ぶ / H: 注視点を艇⇔艇とサメの中間で切替
// 撮影カメラ: テンキー4/6=周回 8/2=上下の角度 +/-=距離 7/9=画角 1/3=注視点の高さ
public class KVCaptureAbyss : MonoBehaviour
{
    static int count;
    bool uiHidden, free, midShark;
    Camera cam, mainCam;
    float az = 210f, el = 8f, dist = 12f, fov = 50f, yOff = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init() { var go = new GameObject("[KVCapture]"); DontDestroyOnLoad(go); go.AddComponent<KVCaptureAbyss>(); }

    void Update()
    {
        var k = Keyboard.current; if (k == null) return;
        if (k.f12Key.wasPressedThisFrame) Capture();
        if (k.uKey.wasPressedThisFrame) { uiHidden = !uiHidden; foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c.isRootCanvas) c.enabled = !uiHidden; }
        if (k.pKey.wasPressedThisFrame) Time.timeScale = Time.timeScale > 0f ? 0f : 1f;
        if (k.tKey.wasPressedThisFrame) Time.timeScale = Time.timeScale < 1f && Time.timeScale > 0f ? 1f : 0.2f;
        if (k.gKey.wasPressedThisFrame) { var s = FindFirstObjectByType<SharkAttack>(); if (s) s.TriggerNow(); }
        if (k.digit5Key.wasPressedThisFrame) midShark = !midShark;
        if (k.digit6Key.wasPressedThisFrame) FixShark();
        if (k.vKey.wasPressedThisFrame) ToggleFree();
        if (k.jKey.wasPressedThisFrame || k.kKey.wasPressedThisFrame)
        {
            var sub = FindFirstObjectByType<SubmarineController>();
            if (sub)
            {
                Vector3 p = k.jKey.wasPressedThisFrame ? new Vector3(30f, -240f, 200f) : new Vector3(-20f, -140f, 110f);
                var rb = sub.GetComponent<Rigidbody>();
                if (rb) { rb.position = p; rb.linearVelocity = Vector3.zero; }
                sub.transform.position = p;
            }
        }
    }

    void LateUpdate()
    {
        if (!free || cam == null) return;
        var k = Keyboard.current; float dt = Time.unscaledDeltaTime;
        if (k.zKey.isPressed) az -= 45 * dt; if (k.cKey.isPressed) az += 45 * dt;
        if (k.yKey.isPressed) el += 25 * dt; if (k.nKey.isPressed) el -= 25 * dt;
        if (k.bKey.isPressed) dist = Mathf.Max(2, dist - 8 * dt); if (k.mKey.isPressed) dist += 8 * dt;
        if (k.digit1Key.isPressed) fov = Mathf.Max(15, fov - 15 * dt); if (k.digit2Key.isPressed) fov = Mathf.Min(100, fov + 15 * dt);
        if (k.digit3Key.isPressed) yOff -= 3 * dt; if (k.digit4Key.isPressed) yOff += 3 * dt;
        var sub = FindFirstObjectByType<SubmarineController>(); if (sub == null) return;
        Vector3 target = sub.transform.position;
        if (midShark) { var s = FindFirstObjectByType<SharkAttack>(); if (s && s.Active) target = Vector3.Lerp(target, s.transform.position, 0.5f); }
        target += Vector3.up * yOff;
        Quaternion rot = Quaternion.Euler(el, sub.transform.eulerAngles.y + az, 0);
        cam.transform.position = target - rot * Vector3.forward * dist;
        cam.transform.LookAt(target);
        cam.fieldOfView = fov;
    }

    void FixShark()
    {
        var s = FindFirstObjectByType<SharkAttack>(); if (s == null) return;
        foreach (var r in s.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var old = mats[i];
                string[] names = { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit" };
                Shader sh = null; foreach (var n in names) { sh = Shader.Find(n); if (sh && sh.isSupported) break; }
                var m = new Material(sh);
                if (old) { foreach (var tp in new[] { "_BaseMap", "_MainTex" }) if (old.HasProperty(tp) && old.GetTexture(tp)) { m.SetTexture("_BaseMap", old.GetTexture(tp)); break; } if (old.HasProperty("_BumpMap") && old.GetTexture("_BumpMap")) { m.SetTexture("_BumpMap", old.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); } Debug.Log($"[KVCapture] {r.name} mat {old.name} shader {old.shader.name} supported={old.shader.isSupported}"); }
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.45f);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    void ToggleFree()
    {
        free = !free;
        if (free)
        {
            mainCam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("[KVCam]"); DontDestroyOnLoad(go);
                cam = go.AddComponent<Camera>();
                var d = go.AddComponent<UniversalAdditionalCameraData>();
                if (mainCam) { cam.CopyFrom(mainCam); var md = mainCam.GetComponent<UniversalAdditionalCameraData>(); if (md) { d.renderPostProcessing = md.renderPostProcessing; d.antialiasing = md.antialiasing; } }
                cam.stereoTargetEye = StereoTargetEyeMask.None; cam.targetTexture = null;
            }
            cam.enabled = true; if (mainCam) mainCam.enabled = false;
        }
        else { if (cam) cam.enabled = false; if (mainCam) mainCam.enabled = true; }
    }

    void Capture()
    {
        var c = free && cam ? cam : Camera.main; if (c == null) return;
        int w = 3840, h = 2160;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        RenderTexture.active = null;
        string dir = Path.Combine(Application.dataPath, "../tmp/kv"); Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, $"abyss_{System.DateTime.Now:HHmmss}_{count++:00}.png");
        File.WriteAllBytes(path, tex.EncodeToPNG()); Destroy(tex); rt.Release();
        Debug.Log("[KVCapture] " + path);
    }
}
