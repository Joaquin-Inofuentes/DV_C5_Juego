using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Redes.Maps;
using Redes.Photon;
using Redes.Player;
using UnityEditor;
using UnityEngine;
using NetworkPlayer = Redes.Player.NetworkPlayer;

/// <summary>
/// Prueba la caminata en el juego de verdad: entra en Play, arranca una partida en pantalla partida (Fusion, animator y
/// camara reales), hace caminar al jugador 1 en 8 direcciones respecto de donde apunta y guarda una tira por direccion y las medidas.
/// Unity -batchmode -projectPath . -buildTarget WebGL -executeMethod WalkProbe.Run -matchseconds 900 -probeOut carpeta -probeFps 60
/// </summary>
public static class WalkProbe
{
    private const int Tile = 220, Shots = 10;
    private const float Warm = 0.6f, ShotEvery = 0.08f;

    private struct Case { public string Name; public float Aim, Rel; public bool Fire, Boost, Gun; }

    private static readonly List<Case> Cases = new List<Case>();
    private static StringBuilder _log;
    private static Camera _cam;
    private static RenderTexture _rt;
    private static Texture2D _sheet;
    private static NetworkPlayer _me;
    private static Animator _animator;
    private static Transform[] _toes;
    private static float _t, _floor, _phase0, _phaseTime, _slip, _speedMin, _speedMax;
    private static int _case = -1, _shot, _slipCount, _lastFrame = -1;
    private static Vector3[] _prev;
    private static bool _started;
    private static double _began;

    private static string Arg(string name, string fallback)
    {
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
    }

    public static void Run()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Redes/Scenes/Game.unity");
        SessionState.SetBool("WalkProbe", true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        if (!SessionState.GetBool("WalkProbe", false)) return;
        foreach (float rel in new[] { 0f, 45f, 90f, 135f, 180f, -135f, -90f, -45f }) Cases.Add(new Case { Name = "aim right, move " + rel, Aim = 90f, Rel = rel });
        Cases.Add(new Case { Name = "aim up, move 0", Aim = 0f, Rel = 0f });
        Cases.Add(new Case { Name = "aim up, move 90", Aim = 0f, Rel = 90f });
        Cases.Add(new Case { Name = "shooting, move 90", Aim = 90f, Rel = 90f, Fire = true });
        Cases.Add(new Case { Name = "boost, move 0", Aim = 90f, Rel = 0f, Boost = true });
        Cases.Add(new Case { Name = "gun, move 0", Aim = 90f, Rel = 0f, Gun = true });
        _log = new StringBuilder();
        EditorApplication.update += Tick;
    }

    private static Vector3 Dir(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

    private static NetworkInputData Drive(int slot, Vector3 at)
    {
        var data = new NetworkInputData();
        if (slot != 0 || _case < 0 || _case >= Cases.Count) { data.AimDirection = new Vector2(at.x, at.z + 8f); return data; }
        Case c = Cases[_case];
        Vector3 aim = Dir(c.Aim), move = Dir(c.Aim + c.Rel);
        data.Move = new Vector2(move.x, move.z);
        data.AimDirection = new Vector2(at.x + aim.x * 8f, at.z + aim.z * 8f);
        data.Buttons.Set(InputButton.Fire, c.Fire && Mathf.Repeat(Time.unscaledTime, 0.24f) < 0.12f);
        return data;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        try { Step(); }
        catch (System.Exception e) { Debug.LogException(e); End(2); }
    }

    private static void Step()
    {
        if (Time.frameCount == _lastFrame) return;
        _lastFrame = Time.frameCount;
        if (_began == 0) _began = EditorApplication.timeSinceStartup;
        if (EditorApplication.timeSinceStartup - _began > 150) { Debug.LogError("WalkProbe timeout"); End(3); return; }

        if (!_started)
        {
            if (Time.frameCount < 10) return;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = int.Parse(Arg("-probeFps", "60"));
            MapDefs.Selected = (int)MapId.FuelDepot;
            PlayerInputSource.Probe = Drive;
            Object.FindAnyObjectByType<Redes.Controllers.GameFlowController>().StartSplit();
            _started = true;
            return;
        }
        if (!Redes.Core.MatchRules.IsPlaying) return;
        if (_me == null) Prepare();

        var match = Object.FindAnyObjectByType<MatchNetworkController>();
        for (int i = 0; i < Pickups.Slots; i++) match.PickupKinds.Set(i, 0);

        float dt = Time.deltaTime;
        _t += dt;
        Vector3 at = _me.transform.position;
        _cam.transform.position = at + new Vector3(0f, 15f, -10f) + Vector3.forward * 2f;      // se dibuja en el proximo cuadro
        if (_case < 0) { if (_t > 1f) Next(); return; }

        Vector3 real = (at - _last) / Mathf.Max(dt, 0.0001f); _last = at;
        _travel += new Vector2(real.x, real.z).magnitude * dt;
        if (_t < Warm) { Remember(); return; }

        float reported = new Vector2(_me.Movement.NetworkVelocity.x, _me.Movement.NetworkVelocity.z).magnitude;
        _speedMin = Mathf.Min(_speedMin, reported); _speedMax = Mathf.Max(_speedMax, reported);
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (_phaseTime == 0f) { _phase0 = state.normalizedTime; _travel0 = _travel; _tick0 = _me.Runner.Tick; _at0 = at; _clock0 = EditorApplication.timeSinceStartup; }
        _phaseTime += dt;
        for (int i = 0; i < 2; i++)
        {
            Vector3 now = _toes[i].position;
            if (now.y < _floor + 0.1f && _prev[i].y < _floor + 0.1f)
            {
                Vector3 d = now - _prev[i]; d.y = 0f;
                _slip += d.magnitude; _slipCount++; _slipTime += dt;
            }
        }
        Remember();
        _frames++; if (_skin.isVisible) _seen++;
        Vector3 off = _pelvis.position - at; off.y = 0f; _lag = Mathf.Max(_lag, off.magnitude);

        if (_t >= Warm + _shot * ShotEvery && _shot < Shots)
        {
            RenderTexture.active = _rt;
            _sheet.ReadPixels(new Rect(0, 0, Tile, Tile), _shot * Tile, (Cases.Count - 1 - _case) * Tile);
            RenderTexture.active = null;
            _shot++;
        }
        if (_shot < Shots || _phaseTime < 1.2f) return;

        float phases = state.normalizedTime - _phase0;
        _log.Append($"{Cases[_case].Name,-24} vel real={(_travel - _travel0) / _phaseTime:F2} informada={_speedMin:F2}..{_speedMax:F2} mult={_animator.GetFloat("MoveSpeedMultiplier"):F2} " +
                    $"ciclos/s={phases / _phaseTime:F2} estado={(state.IsName("Run") ? "Run" : state.IsName("Idle") ? "Idle" : "?")} pie apoyado patina={(_slipTime > 0 ? _slip / _slipTime : -1):F2} u/s ({_slipCount} muestras) fps={1f / Time.smoothDeltaTime:F0} ticks/s={(_me.Runner.Tick - _tick0) / _phaseTime:F1} reloj={(EditorApplication.timeSinceStartup - _clock0):F2}/{_phaseTime:F2}s neto/tick={(at - _at0).magnitude / Mathf.Max(1, _me.Runner.Tick - _tick0):F3} cuerpo visible={_seen}/{_frames} pelvis lejos={_lag:F2} modelo lejos={_animator.transform.localPosition.magnitude:F2}\n");
        Next();
    }

    private static int _tick0, _seen, _frames;
    private static float _lag;
    private static Vector3 _at0;
    private static Transform _pelvis;
    private static SkinnedMeshRenderer _skin;
    private static double _clock0;
    private static float _travel, _travel0, _slipTime;
    private static Vector3 _last;

    private static void Remember() { for (int i = 0; i < 2; i++) _prev[i] = _toes[i].position; }

    private static void Prepare()
    {
        _me = PlayerRegistry.All.First(p => p.Object.HasInputAuthority);
        _animator = _me.GetComponentInChildren<Animator>();
        var all = _animator.GetComponentsInChildren<Transform>();
        _toes = new[] { all.First(t => t.name.EndsWith("L Toe0")), all.First(t => t.name.EndsWith("R Toe0")) };
        _prev = new Vector3[2];
        _pelvis = all.First(t => t.name.EndsWith("Pelvis"));
        _skin = _animator.GetComponentInChildren<SkinnedMeshRenderer>();
        _log.Append($"animator culling={_animator.cullingMode} update={_animator.updateMode} rootMotion={_animator.applyRootMotion} skins={string.Join(",", _animator.GetComponentsInChildren<SkinnedMeshRenderer>().Select(k => k.name))} rootBone={_skin.rootBone?.name} interp={_pelvis.GetComponent<Rigidbody>()?.interpolation}\n");
        foreach (var box in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            if (box.name == "Block" || box.name == "Barrel") { box.enabled = false; if (box.name == "Barrel") box.GetComponent<Renderer>().enabled = false; }
        _rt = new RenderTexture(Tile, Tile, 24) { antiAliasing = 4 };
        _cam = new GameObject("probe").AddComponent<Camera>();
        _cam.fieldOfView = 15f; _cam.targetTexture = _rt; _cam.transform.rotation = Quaternion.Euler(60f, 0f, 0f);
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _sheet = new Texture2D(Tile * Shots, Tile * Cases.Count, TextureFormat.RGB24, false);
        _t = 0f;
        float height = _animator.GetComponentInChildren<SkinnedMeshRenderer>().bounds.size.y;
        _floor = Mathf.Min(_toes[0].position.y, _toes[1].position.y);
        _log.Append($"altura={height:F2} piso(toe)={_floor:F3} fov juego={Camera.main.fieldOfView} tick={_me.Runner.DeltaTime:F4}\n");
    }

    private static void Next()
    {
        _case++;
        if (_case >= Cases.Count) { End(0); return; }
        Case c = Cases[_case];
        float speed = c.Boost ? 8f : 5f;
        _me.Movement.Place(MapDefs.Center(MapId.FuelDepot) + new Vector3(8f, 0.05f, -12.3f) - Dir(c.Aim + c.Rel) * speed * 1f);
        _me.Movement.SpeedBoost = default;
        if (c.Boost) _me.Movement.Boost(30f);
        _me.Shooting.Equip(c.Gun ? 4 : 0);
        _t = 0f; _shot = 0; _phaseTime = 0f; _slip = 0f; _slipCount = 0; _slipTime = 0f; _travel = 0f; _seen = _frames = 0; _lag = 0f;
        _speedMin = float.MaxValue; _speedMax = 0f; _last = _me.transform.position;
        Remember();
    }

    private static void End(int code)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool("WalkProbe", false);
        string dir = Arg("-probeOut", "Temp"), fps = Arg("-probeFps", "60");
        File.WriteAllText(Path.Combine(dir, $"walk_{fps}.txt"), _log.ToString());
        if (_sheet != null) { _sheet.Apply(); File.WriteAllBytes(Path.Combine(dir, $"walk_{fps}.png"), _sheet.EncodeToPNG()); }
        EditorApplication.Exit(code);
    }
}
