using System.Collections.Generic;
using Redes.Core;
using Redes.Maps;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>
    /// Lo unico que se ve sobre el juego, por cada vista de esta pantalla (una, o dos en pantalla partida): la barra de
    /// vida debajo de cada soldado y la flecha que dice donde esta el enemigo. Ademas pone el arma en su mano.
    /// </summary>
    public class MatchOverlayView : MonoBehaviour
    {
        private const float Margin = 0.09f, BarWidth = 64f, BarHeight = 9f, BarAbove = 40f;
        private static readonly Color EnemyColor = new Color(1f, 0.25f, 0.2f), AllyColor = new Color(0.35f, 0.75f, 1f);
        private static readonly Color MineColor = new Color(0.3f, 0.95f, 0.4f);
        private static Sprite _arrow;

        private class Bar
        {
            public RectTransform Root, Fill;
            public Image Paint;
            public int Health = -1;
        }

        private class View
        {
            public RectTransform Root, Arrow, Goal;
            public readonly Bar[] Bars = new Bar[MatchSetup.MaxSoldiers];
        }

        private class Look
        {
            public int Weapon;
            public GameObject Gun;
            public Vector3 Last;
            public bool Seen;
        }

        private readonly View[] _views = new View[2];
        private readonly Dictionary<NetworkPlayer, Look> _looks = new Dictionary<NetworkPlayer, Look>();
        private Canvas _canvas;
        private Camera _second;
        private Text _score, _hint;
        private Image _scorePlate, _hintPlate;
        private float _hintUntil;
        private static readonly Color GoalColor = new Color(1f, 0.85f, 0.2f);
        private string _scored;
        private float _nextScore;

        private void Awake()
        {
            var go = new GameObject("Overlay", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            _canvas = go.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 6;   // por encima del destello de dano de la pantalla partida
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1024f, 600f);
            scaler.matchWidthOrHeight = 0.5f;
            OrientedScaler.Add(scaler, new Vector2(600f, 1060f));
            for (int i = 0; i < _views.Length; i++) _views[i] = Build(i);
            _scorePlate = Box(_canvas.transform, "Score Plate", new Color(0f, 0f, 0f, 0.55f));
            _scorePlate.gameObject.SetActive(false);
            _hintPlate = Box(_canvas.transform, "Hint Plate", new Color(0f, 0f, 0f, 0.65f));
            _hintPlate.gameObject.SetActive(false);
            _score = new GameObject("Score", typeof(Text)).GetComponent<Text>();
            _score.transform.SetParent(_canvas.transform, false);
            _score.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _score.fontSize = 22;
            _score.fontStyle = FontStyle.Bold;
            _score.alignment = TextAnchor.MiddleRight;
            _score.raycastTarget = false;
            _score.horizontalOverflow = HorizontalWrapMode.Overflow;
            _score.verticalOverflow = VerticalWrapMode.Overflow;
            _score.gameObject.AddComponent<Outline>().effectDistance = new Vector2(1.5f, -1.5f);

            _hint = new GameObject("Hint", typeof(Text)).GetComponent<Text>();
            _hint.transform.SetParent(_canvas.transform, false);
            _hint.font = _score.font;
            _hint.fontSize = 15;
                        _hint.alignment = TextAnchor.MiddleCenter;
            _hint.raycastTarget = false;
            _hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            _hint.verticalOverflow = VerticalWrapMode.Overflow;
            _hint.gameObject.AddComponent<Outline>().effectDistance = new Vector2(1f, -1f);
            // Una tira fina pegada al borde de abajo: no tapa el juego.
            _hint.rectTransform.anchorMin = _hint.rectTransform.anchorMax = _hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            _hint.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            _hint.rectTransform.sizeDelta = new Vector2(1000f, 20f);
            _hint.gameObject.SetActive(false);
        }

        /// <summary>Durante la cuenta regresiva: que hay que hacer y con que.</summary>
        private void Hint()
        {
            var match = Photon.MatchNetworkController.Instance;
            bool live = match != null && match.Object != null && match.Object.IsValid && !CinematicView.Busy;
            // En la cuenta regresiva y unos segundos mas, para que alcance a leerse.
            // Los primeros segundos de pelea (ya no hay cuenta regresiva).
            if (live && match.Phase == MatchPhase.Playing && match.Elapsed < 1f) _hintUntil = Time.unscaledTime + 8f;
            bool show = live && match.Phase != MatchPhase.Finished && Time.unscaledTime < _hintUntil;
            string news = News(match, live);
            show |= news != null;
            if (_hint.gameObject.activeSelf == show && news == _shownNews) return;
            _shownNews = news;
            _hint.gameObject.SetActive(show);
            _hintPlate.gameObject.SetActive(show);
            if (!show) return;
            string side = MatchSetup.War && !SplitScreen.Split && PlayerRegistry.Local != null ? (PlayerRegistry.Local.Team == PlayerTeam.Red ? "Eres ROJO. " : "Eres AZUL. ") : "";
            _hint.text = news ?? side + Help.Goal(MatchSetup.Active, match.Level) + "   ·   " + Help.Controls(Photon.TouchSticks.Active, SplitScreen.Split);
            _hint.fontSize = 15;
            // En vertical va en dos o tres renglones; apaisado en uno solo, achicando la letra si hace falta.
            _hint.horizontalOverflow = Tall.Now ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            _hint.rectTransform.sizeDelta = new Vector2(Tall.Now ? 580f : 1000f, 20f);
            if (!Tall.Now && _hint.preferredWidth > 1000f) _hint.fontSize = Mathf.FloorToInt(15f * 1000f / _hint.preferredWidth);
            if (Tall.Now) _hint.rectTransform.sizeDelta = new Vector2(580f, _hint.preferredHeight);   // que el segundo renglon no se corte
            var rect = _hintPlate.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 0f);
            rect.sizeDelta = new Vector2(Mathf.Min(_hint.preferredWidth + 16f, Tall.Now ? 600f : 1100f), _hint.preferredHeight + 4f);
        }

        private string _news, _shownNews;
        private float _newsUntil;
        private int _level = 1, _ourTowers = 2, _theirTowers = 2;

        /// <summary>Aviso corto en MOBA y RTS: subir de nivel y torres caidas.</summary>
        private string News(Photon.MatchNetworkController match, bool live)
        {
            var all = PlayerRegistry.All;
            NetworkPlayer me = null;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].Object != null && all[i].Object.HasInputAuthority && !all[i].IsBot) { me = all[i]; break; }
            if (!live || !MatchSetup.War || me == null || match.Phase != MatchPhase.Playing || match.LevelBlue == 0)
            {
                _level = 1;
                _ourTowers = _theirTowers = MatchSetup.Active == Mode.Moba ? 2 : 1;
                return null;
            }
            bool red = me.Team == PlayerTeam.Red;
            int level = red ? match.LevelRed : match.LevelBlue;
            int ours = Modes.War.Towers(match, me.Team), theirs = Modes.War.Towers(match, red ? PlayerTeam.Blue : PlayerTeam.Red);
            string news = theirs < _theirTowers ? "TORRE ENEMIGA CAÍDA - ATACA LA BASE" : ours < _ourTowers ? "PERDIMOS UNA TORRE"
                : level > _level && MatchSetup.Active == Mode.Moba ? $"¡NIVEL {level}! MÁS DAÑO" : null;
            _level = level; _ourTowers = ours; _theirTowers = theirs;
            if (news != null) { _news = news; _newsUntil = Time.unscaledTime + 2.5f; }
            return Time.unscaledTime < _newsUntil ? _news : null;
        }

        private View Build(int index)
        {
            var view = new View { Root = Rect(_canvas.transform, "View " + index) };
            for (int i = 0; i < view.Bars.Length; i++)
            {
                var bar = view.Bars[i] = new Bar { Root = Box(view.Root, "Health " + i, new Color(0f, 0f, 0f, 0.7f)).rectTransform };
                bar.Root.sizeDelta = new Vector2(BarWidth, BarHeight);
                bar.Paint = Box(bar.Root, "Fill", MineColor);
                bar.Fill = bar.Paint.rectTransform;
                bar.Fill.anchorMin = Vector2.zero;
                bar.Fill.anchorMax = Vector2.one;
                bar.Fill.offsetMin = new Vector2(1.5f, 1.5f);
                bar.Fill.offsetMax = new Vector2(-1.5f, -1.5f);
            }
            var arrow = Box(view.Root, "Arrow", EnemyColor);
            arrow.sprite = Arrow();
            view.Arrow = arrow.rectTransform;
            view.Arrow.sizeDelta = new Vector2(44f, 44f);
            var goal = Box(view.Root, "Goal", GoalColor);
            goal.sprite = Arrow();
            view.Goal = goal.rectTransform;
            view.Goal.sizeDelta = new Vector2(36f, 36f);
            view.Root.gameObject.AddComponent<Canvas>();   // lo que se mueve cada cuadro no rearma el texto
            view.Root.gameObject.SetActive(false);
            return view;
        }

        private static Image Box(Transform parent, string name, Color color)
        {
            var image = new GameObject(name, typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, false);
            return image;
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Flecha que apunta hacia arriba.</summary>
        private static Sprite Arrow()
        {
            if (_arrow != null) return _arrow;
            const int n = 48;
            var texture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float across = Mathf.Abs(x - (n - 1) / 2f);
                    bool head = across <= (n - 4 - y) * 0.55f && y >= 6;
                    bool notch = y < 16 && across < (16 - y) * 1.2f;
                    pixels[y * n + x] = head && !notch ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            return _arrow = Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        }

        private void LateUpdate()
        {
            bool playing = MatchRules.IsPlaying && !CinematicView.Busy;
            Score(playing);
            Hint();
            var players = PlayerRegistry.All;
            for (int i = 0; i < players.Count; i++) Dress(players[i]);

            int count = SplitScreen.Split ? 2 : 1;
            for (int v = 0; v < _views.Length; v++)
            {
                NetworkPlayer me = v < count && playing ? Own(v) : null;
                Camera camera = me == null ? null : v == 0 ? Camera.main : SecondCamera();
                View view = _views[v];
                bool show = me != null && camera != null;
                if (view.Root.gameObject.activeSelf != show) view.Root.gameObject.SetActive(show);
                if (show) Draw(view, v, me, camera);
            }
        }

        private Camera SecondCamera()
        {
            if (_second == null)
            {
                var go = GameObject.Find("Camera P2");
                if (go != null) _second = go.GetComponent<Camera>();
            }
            return _second;
        }

        private static NetworkPlayer Own(int slot)
        {
            if (!SplitScreen.Split) return PlayerRegistry.Local != null && Valid(PlayerRegistry.Local) ? PlayerRegistry.Local : null;
            NetworkPlayer seated = PlayerRegistry.BySeat(slot);
            if (seated != null) return seated;
            return null;
        }

        private static bool Valid(NetworkPlayer p) => p != null && p.Object != null && p.Object.IsValid;

        private void Draw(View view, int index, NetworkPlayer me, Camera camera)
        {
            UnityEngine.Rect area = camera.rect;
            view.Root.anchorMin = area.min;
            view.Root.anchorMax = area.max;

            float facing = SplitScreen.Split ? SplitScreen.Facing(index) : 0f;
            Vector2 size = view.Root.rect.size;
            Quaternion seat = Quaternion.Euler(0f, 0f, facing);

            Vector3? enemy = null;
            float nearest = float.MaxValue;
            var all = PlayerRegistry.All;
            int used = 0;
            for (int i = 0; i < all.Count && used < view.Bars.Length; i++)
            {
                NetworkPlayer p = all[i];
                if (!Valid(p) || !p.Health.IsAlive) continue;
                if (!NetworkPlayer.Allied(me, p))
                {
                    float d = (p.transform.position - me.transform.position).sqrMagnitude;
                    if (d < nearest) { nearest = d; enemy = p.transform.position; }
                }
                Health(view.Bars[used++], p, p == me ? MineColor : NetworkPlayer.Allied(me, p) ? AllyColor : EnemyColor, camera, size, seat);
            }
            for (int i = used; i < view.Bars.Length; i++) Show(view.Bars[i].Root, false);

            var match = Photon.MatchNetworkController.Instance;
            if (MatchSetup.Zombies && match != null && me.Infected == 0)
                for (int i = 0; i < Modes.Zombies.Slots; i++)
                {
                    if (match.ZombieKinds[i] == 0) continue;
                    float d = (match.ZombieSpots[i] - me.transform.position).sqrMagnitude;
                    if (d < nearest) { nearest = d; enemy = match.ZombieSpots[i]; }
                }
            if (MatchSetup.War && match != null)
                for (int i = 0; i < Modes.War.Slots; i++)
                {
                    int kind = match.UnitKinds[i];
                    if (kind == 0 || Modes.War.SideOf(kind) == me.Team || Modes.War.Shielded(match, i)) continue;
                    float d = (match.UnitSpots[i] - me.transform.position).sqrMagnitude;
                    if (d < nearest) { nearest = d; enemy = match.UnitSpots[i]; }
                }
            Point(view.Arrow, enemy, camera, size, facing);

            Vector3? goal = null;
            if (MatchSetup.Active == Mode.Campaign && match != null)
            {
                float best = float.MaxValue;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 spot = match.MissionSpots[i];
                    if (spot == Vector3.zero) continue;
                    float d = (spot - me.transform.position).sqrMagnitude;
                    if (d < best) { best = d; goal = spot; }
                }
            }
            if (MatchSetup.War && match != null) goal = Modes.War.Objective(match, me.Team, me.transform.position);
            Point(view.Goal, goal, camera, size, facing);
        }

        /// <summary>"Debajo" es debajo para quien mira esa vista, aunque este girada.</summary>
        private static void Health(Bar bar, NetworkPlayer p, Color color, Camera camera, Vector2 size, Quaternion seat)
        {
            Vector3 point = camera.WorldToViewportPoint(p.transform.position);
            bool visible = point.z > 0f && point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
            Show(bar.Root, visible);
            if (!visible) return;

            // La vida va encima de la cabeza: debajo del soldado queda el nombre.
            Vector2 below = seat * new Vector2(0f, BarAbove);
            var anchor = new Vector2(point.x + below.x / size.x, point.y + below.y / size.y);
            bar.Root.anchorMin = bar.Root.anchorMax = anchor;
            bar.Root.anchoredPosition = Vector2.zero;
            bar.Root.localRotation = seat;

            int health = p.Health.CurrentHealth;
            if (bar.Paint.color != color) bar.Paint.color = color;
            if (health == bar.Health) return;
            bar.Health = health;
            bar.Fill.anchorMax = new Vector2(Mathf.Clamp01((float)health / Mathf.Max(GameConstants.DEFAULT_MAX_HEALTH, p.Health.MaxHealth)), 1f);
        }

        /// <summary>Marcador del modo, junto al reloj (en pantalla partida, sobre la linea divisoria).</summary>
        private void Score(bool playing)
        {
            var match = Photon.MatchNetworkController.Instance;
            bool show = playing && match != null && match.Object != null && match.Object.IsValid;
            if (_score.gameObject.activeSelf != show)
            {
                _score.gameObject.SetActive(show);
                _scorePlate.gameObject.SetActive(show);
            }
            if (!show || Time.unscaledTime < _nextScore) return;
            _nextScore = Time.unscaledTime + 0.2f;

            LimoBar(match);
            string text = Text(match);
            if (text == _scored) return;
            _scored = _score.text = text;
            // El marcador de RTS va en dos renglones mas grandes: en un telefono una linea larga no se lee.
            bool two = text.IndexOf('\n') >= 0;
            _score.fontSize = two ? 26 : 22;
            float high = two ? 64f : 30f;
            var rect = _score.rectTransform;
            var corner = !SplitScreen.Split ? new Vector2(1f, 1f) : new Vector2(0.5f, 1f);
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            _score.alignment = corner.x < 1f ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            rect.sizeDelta = new Vector2(MatchSetup.War ? 620f : 220f, high);
            rect.anchoredPosition = !SplitScreen.Split ? (MatchSetup.War && Screen.width > Screen.height ? new Vector2(-112f, -8f) : new Vector2(-10f, -96f)) : new Vector2(0f, -96f);

            var plate = _scorePlate.rectTransform;
            float width = _score.preferredWidth + 14f;
            plate.anchorMin = plate.anchorMax = plate.pivot = corner;
            plate.sizeDelta = new Vector2(width, high);
            plate.anchoredPosition = rect.anchoredPosition + new Vector2(corner.x < 1f ? 0f : 7f, 0f);
        }

        private Image _limoBack, _limoFill;
        private Text _limoName;

        /// <summary>La vida de la limusina: una barra fina arriba, al centro.</summary>
        private void LimoBar(Photon.MatchNetworkController match)
        {
            bool show = MatchSetup.Active == Mode.Escort && match.Phase == MatchPhase.Playing;
            if (_limoBack == null)
            {
                if (!show) return;
                _limoBack = Box(_canvas.transform, "Limo Bar", new Color(0f, 0f, 0f, 0.6f));
                _limoFill = Box(_limoBack.transform, "Fill", Color.white);
                _limoName = new GameObject("Name", typeof(Text)).GetComponent<Text>();
                _limoName.transform.SetParent(_limoBack.transform, false);
                _limoName.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _limoName.fontSize = 11;
                _limoName.fontStyle = FontStyle.Bold;
                _limoName.alignment = TextAnchor.MiddleCenter;
                _limoName.horizontalOverflow = HorizontalWrapMode.Overflow;
                _limoName.verticalOverflow = VerticalWrapMode.Overflow;
                _limoName.rectTransform.sizeDelta = new Vector2(300f, 14f);
                _limoName.rectTransform.anchoredPosition = new Vector2(0f, -12f);
                _limoName.gameObject.AddComponent<Outline>();
                var back = _limoBack.rectTransform;
                back.anchorMin = back.anchorMax = back.pivot = new Vector2(0.5f, 1f);
                back.anchoredPosition = new Vector2(0f, -4f);
                back.sizeDelta = new Vector2(420f, 8f);
                var fill = _limoFill.rectTransform;
                fill.anchorMin = fill.anchorMax = fill.pivot = new Vector2(0f, 0.5f);
                fill.anchoredPosition = new Vector2(1f, 0f);
            }
            _limoBack.gameObject.SetActive(show);
            if (!show) return;
            float part = Mathf.Clamp01(match.LimoHealth / (float)Modes.Objectives.LimoMaxHealth);
            _limoFill.rectTransform.sizeDelta = new Vector2(418f * part, 6f);
            _limoFill.color = Color.Lerp(new Color(0.95f, 0.25f, 0.2f), new Color(0.35f, 0.9f, 0.4f), part);
            _limoName.text = "LIMUSINA " + Mathf.CeilToInt(part * 100f) + "%";
        }

        private static string Text(Photon.MatchNetworkController match)
        {
            int goal = MatchSetup.ScoreToWin;
            switch (MatchSetup.Active)
            {
                case Mode.Teams: return $"<color=#6fc3ff>AZUL {match.ScoreBlue}</color> - <color=#ff6a55>{match.ScoreRed} ROJO</color>  · META {goal}";
                case Mode.Flags: return $"BANDERAS <color=#6fc3ff>AZUL {match.ScoreBlue}</color> - <color=#ff6a55>{match.ScoreRed} ROJO</color>  · META {goal}";
                case Mode.Escort:
                    return $"RECORRIDO {Mathf.RoundToInt(match.LimoTravel * 100f / Modes.Objectives.PathLength)}%";
                case Mode.Moba:
                    return $"BASE <color=#6fc3ff>{Modes.War.CoreHealth(match, PlayerTeam.Blue)}%</color> - <color=#ff6a55>{Modes.War.CoreHealth(match, PlayerTeam.Red)}%</color>  · NV {match.LevelBlue} - {match.LevelRed}";
                case Mode.Rts:
                    var mine = PlayerRegistry.Local != null ? PlayerRegistry.Local.Team : PlayerTeam.Blue;
                    int gold = mine == PlayerTeam.Red ? match.GoldRed : match.GoldBlue, army = Modes.War.Army(match, mine), held = Modes.War.Held(match, mine);
                    Photon.TouchSticks.CommandState(gold, army);
                    var story = Modes.Story.At(match.Level);
                    if (story != null)
                    {
                        int boss = 0;
                        for (int i = 0; i < Modes.War.Slots; i++)
                            if (match.UnitKinds[i] != 0 && Modes.War.TypeOf(match.UnitKinds[i]) == Modes.UnitType.General) boss = Mathf.Min(100, Mathf.CeilToInt(match.UnitHealth[i] * 100f / Modes.War.MaxHealth(match.UnitKinds[i])));
                        string aim = story.Goal == Modes.StoryGoal.Survive ? $"AGUANTA {match.StoryLeft}s" : story.Goal == Modes.StoryGoal.Capture ? $"TOMA LOS 3 · {match.StoryLeft}s" : story.Goal == Modes.StoryGoal.Boss ? $"GENERAL DE HIERRO {boss}%" : $"BASE ENEMIGA <color=#ff6a55>{Modes.War.CoreHealth(match, PlayerTeam.Red)}%</color>";
                        return $"ORO {gold} +{6 + 2 * held}/s · TROPAS {army}/{Modes.War.ArmyCap} · BASE <color=#6fc3ff>{Modes.War.CoreHealth(match, PlayerTeam.Blue)}%</color>\n{aim}";
                    }
                    return $"ORO {gold} +{6 + 2 * held}/s · PUNTOS <color=#6fc3ff>{Modes.War.Held(match, PlayerTeam.Blue)}</color> - <color=#ff6a55>{Modes.War.Held(match, PlayerTeam.Red)}</color>\nTROPAS {army}/{Modes.War.ArmyCap} · BASE <color=#6fc3ff>{Modes.War.CoreHealth(match, PlayerTeam.Blue)}%</color> - <color=#ff6a55>{Modes.War.CoreHealth(match, PlayerTeam.Red)}%</color>";
                case Mode.Campaign when match.Refuge:
                case Mode.Survival when match.Refuge:
                    return "<color=#50ff90>REFUGIO</color>";
                case Mode.Versus:
                    int up = 0, total = 0;
                    foreach (NetworkPlayer p in PlayerRegistry.All)
                        if (Valid(p) && p.Infected == 0) { total++; if (p.Health.IsAlive) up++; }
                    return $"<color=#6fc3ff>SOBREVIVIENTES {up}/{total}</color>";
                case Mode.Survival:
                    if (match.Wave == 0) return "SE VIENE LA PRIMERA OLEADA";
                    return match.ZombiesLeft > 0 ? $"OLEADA {match.Wave} · QUEDAN {match.ZombiesLeft}" : $"OLEADA {match.Wave} SUPERADA · VIENE OTRA";
                case Mode.Campaign:
                    var chapter = Modes.Campaign.At(match.Level);
                    switch (chapter.Goal)
                    {
                        case Modes.Goal.Hold: return $"AGUANTA {Mathf.CeilToInt(match.ObjectiveSeconds)}s";
                        case Modes.Goal.Nests: return $"NIDOS {match.MissionDone}/{chapter.Target}";
                        case Modes.Goal.Samples: return $"MUESTRAS {match.MissionDone}/{chapter.Target}";
                        case Modes.Goal.Hunt: return $"BRUTOS {match.MissionDone}/{chapter.Target}";
                        case Modes.Goal.Boss: return match.MissionDone > 0 ? $"JEFE {match.MissionDone}%" : Modes.Enemies.All[chapter.Boss].Name;
                        case Modes.Goal.Plates: return $"PUERTAS {match.MissionDone}/{chapter.Target} · PLACAS {match.PuzzleStep}";
                        case Modes.Goal.Code: return $"CÓDIGO {match.MissionDone}/{chapter.Target} · {match.PuzzleStep}/4";
                        case Modes.Goal.Carry: return $"COMBUSTIBLE {match.MissionDone}/{chapter.Target}";
                        case Modes.Goal.Escape: return match.ObjectiveSeconds > 0f ? $"HELICÓPTERO EN {Mathf.CeilToInt(match.ObjectiveSeconds)}s" : "¡VE A LA ZONA!";
                        default: return $"QUEDAN ZOMBIES {match.ZombiesLeft}";
                    }
                default:
                    var local = PlayerRegistry.Local;
                    int top = 0;
                    foreach (NetworkPlayer p in PlayerRegistry.All) if (Valid(p)) top = Mathf.Max(top, p.Kills);
                    return SplitScreen.Split || local == null ? $"MEJOR {top} /{goal}" : $"TÚ {local.Kills} · MEJOR {top} · META {goal}";
            }
        }

        private static void Show(Component target, bool visible)
        {
            if (target.gameObject.activeSelf != visible) target.gameObject.SetActive(visible);
        }

        private static void Point(RectTransform arrow, Vector3? enemy, Camera camera, Vector2 size, float facing)
        {
            Show(arrow, enemy.HasValue);
            if (!enemy.HasValue) return;

            Vector3 target = enemy.Value;
            Vector3 point = camera.WorldToViewportPoint(target + Vector3.up);
            bool visible = point.z > 0f && point.x > 0.04f && point.x < 0.96f && point.y > 0.06f && point.y < 0.94f;
            Vector2 anchor;
            float angle, scale;
            if (visible)   // marca sobre su cabeza, apuntandole
            {
                Vector3 head = camera.WorldToViewportPoint(target + Vector3.up * 4.2f);
                anchor = new Vector2(Mathf.Clamp(head.x, 0.04f, 0.96f), Mathf.Clamp(head.y, 0.05f, 0.95f));
                angle = facing + 180f;
                scale = 0.6f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f;
            }
            else           // flecha en el borde, hacia donde esta
            {
                var offset = new Vector2(point.x - 0.5f, point.y - 0.5f) * (point.z > 0f ? 1f : -1f);
                float reach = (0.5f - Margin) / Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)));
                anchor = new Vector2(0.5f, 0.5f) + offset * reach;
                Vector2 pixels = Vector2.Scale(offset, size);
                angle = Mathf.Atan2(pixels.y, pixels.x) * Mathf.Rad2Deg - 90f;
                scale = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.12f;
            }

            arrow.anchorMin = arrow.anchorMax = anchor;
            arrow.anchoredPosition = Vector2.zero;
            arrow.localEulerAngles = new Vector3(0f, 0f, angle);
            arrow.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Arma visible en la mano y un destello cuando alguien salta a otro lado.</summary>
        private void Dress(NetworkPlayer p)
        {
            if (!Valid(p)) return;
            if (!_looks.TryGetValue(p, out Look look)) _looks[p] = look = new Look();

            Vector3 at = p.transform.position;
            if (look.Seen && (at - look.Last).sqrMagnitude > 30f && MatchRules.IsPlaying) VFXManager.Instance?.PlayShockwave(at, 1.6f);
            look.Last = at;
            look.Seen = true;

            int weapon = p.Health.IsAlive ? p.Shooting.WeaponIndex : 0;
            if (weapon == look.Weapon) return;
            look.Weapon = weapon;
            if (look.Gun != null) MeshKit.Dispose(look.Gun);
            if (weapon == 0) return;

            var kit = new MeshKit();
            PickupView.Gun(kit, Weapon.KindOf(weapon), new Color(0.16f, 0.17f, 0.2f), Weapon.All[weapon].Color);
            look.Gun = kit.Build("Gun", null);
            look.Gun.transform.SetParent(p.transform, false);
            look.Gun.transform.localPosition = new Vector3(0.3f, 2.35f, 1f);
            look.Gun.transform.localScale = Vector3.one * 1.5f;
        }
    }
}
