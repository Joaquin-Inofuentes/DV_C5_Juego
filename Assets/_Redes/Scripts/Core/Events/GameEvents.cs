namespace Redes.Core
{
    /// <summary>Sucesos que viajan por <see cref="GameBus"/>. Solo datos, sin logica.</summary>
    public readonly struct ScreenShown
    {
        public readonly string Screen;
        public ScreenShown(string screen) => Screen = screen;
    }

    public readonly struct ModeChosen
    {
        public readonly Mode Mode;
        public readonly string Connection;
        public ModeChosen(Mode mode, string connection) { Mode = mode; Connection = connection; }
    }

    /// <summary>Una muestra de los controles del jugador (slot 1 = segundo jugador en pantalla dividida).</summary>
    public readonly struct InputSampled
    {
        public readonly int Slot, Buttons;
        public readonly bool Touch;
        public InputSampled(int slot, int buttons, bool touch) { Slot = slot; Buttons = buttons; Touch = touch; }
    }

    /// <summary>El anfitrion anuncio el resultado; llega en todos los aparatos.</summary>
    public readonly struct MatchResultAnnounced
    {
        public readonly bool Won, Draw;
        public readonly float Seconds;
        public MatchResultAnnounced(bool won, bool draw, float seconds) { Won = won; Draw = draw; Seconds = seconds; }
    }

    /// <summary>Los numeros del jugador de este aparato al terminar o al irse.</summary>
    public struct MatchNumbers
    {
        public Mode Mode;
        public int Map, Level, People, Bots, Kills, Deaths, Streak, Shots;
        public string Connection, PlayerName;
        public float Seconds, Fps;
    }

    public readonly struct MatchStarted
    {
        public readonly MatchNumbers Numbers;
        public MatchStarted(MatchNumbers numbers) => Numbers = numbers;
    }

    public readonly struct MatchEnded
    {
        public readonly MatchNumbers Numbers;
        public readonly bool Won, Draw;
        public MatchEnded(MatchNumbers numbers, bool won, bool draw) { Numbers = numbers; Won = won; Draw = draw; }
    }

    /// <summary>Se fue antes del final.</summary>
    public readonly struct MatchLeft
    {
        public readonly MatchNumbers Numbers;
        public MatchLeft(MatchNumbers numbers) => Numbers = numbers;
    }

    /// <summary>La tabla final ya calculo el nivel de la sesion.</summary>
    public readonly struct LevelShown
    {
        public readonly int Level;
        public LevelShown(int level) => Level = level;
    }

    public readonly struct OptionChanged
    {
        public readonly string Option, Value;
        public OptionChanged(string option, string value) { Option = option; Value = value; }
    }


    /// <summary>El sonido se corto (carga, ventana afuera, menu) o volvio.</summary>
    public readonly struct AudioGateChanged
    {
        public readonly bool Blocked;
        public AudioGateChanged(bool blocked) => Blocked = blocked;
    }

    public enum FlagMoment { Taken, Dropped, Returned, Captured }

    /// <summary>Algo paso con una bandera. Ours es la del equipo de quien mira; Mine, que la lleva el mismo.</summary>
    public readonly struct FlagChanged
    {
        public readonly FlagMoment Moment;
        public readonly bool Ours, Mine;
        public readonly int Flag;
        public FlagChanged(FlagMoment moment, int flag, bool ours, bool mine) { Moment = moment; Flag = flag; Ours = ours; Mine = mine; }
    }

    // Pedidos de efectos: la simulacion dice que paso y la presentacion (o un mod) decide como se ve y suena.

    public readonly struct SoundRequested
    {
        public readonly UnityEngine.AudioClip Clip;
        public readonly float Volume, Vary;
        public readonly bool Own;
        public SoundRequested(UnityEngine.AudioClip clip, float volume, float vary = 0f, bool own = false) { Clip = clip; Volume = volume; Vary = vary; Own = own; }
    }

    public readonly struct ShakeRequested
    {
        public readonly float Strength, Seconds;
        public ShakeRequested(float strength, float seconds) { Strength = strength; Seconds = seconds; }
    }

    public readonly struct BulletFired
    {
        public readonly UnityEngine.GameObject Bullet;
        public readonly bool Heavy;
        public BulletFired(UnityEngine.GameObject bullet, bool heavy) { Bullet = bullet; Heavy = heavy; }
    }

    public readonly struct SoldierFaded
    {
        public readonly UnityEngine.GameObject Soldier;
        public readonly float Alpha;
        public SoldierFaded(UnityEngine.GameObject soldier, float alpha) { Soldier = soldier; Alpha = alpha; }
    }

    public readonly struct CameraFollowRequested
    {
        public readonly UnityEngine.Vector3 At;
        public CameraFollowRequested(UnityEngine.Vector3 at) => At = at;
    }

    public readonly struct HitLanded { }

    public readonly struct TeamShown
    {
        public readonly UnityEngine.GameObject Soldier;
        public readonly PlayerTeam Team;
        public readonly int Seat;
        public TeamShown(UnityEngine.GameObject soldier, PlayerTeam team, int seat) { Soldier = soldier; Team = team; Seat = seat; }
    }

    public enum FxKind { Sparks, Ring, Mote, Puff, Chips, Flash, Explosion, Hit, Blood, Ouch, Shockwave, Debris, Spark }

    /// <summary>Un efecto visual que pide la simulacion; la presentacion decide como se ve.</summary>
    public readonly struct FxRequested
    {
        public readonly FxKind Kind;
        public readonly UnityEngine.Vector3 At, Way;
        public readonly UnityEngine.Color Color;
        public readonly float Size, Life;
        public readonly int Count;

        public FxRequested(FxKind kind, UnityEngine.Vector3 at, UnityEngine.Color color = default, float size = 1f, float life = 0.5f, int count = 1, UnityEngine.Vector3 way = default)
        { Kind = kind; At = at; Color = color; Size = size; Life = life; Count = count; Way = way; }
    }

    public readonly struct MusicDuckRequested
    {
        public readonly float Seconds;
        public MusicDuckRequested(float seconds) => Seconds = seconds;
    }

    // Lo que la red y la sesion le piden a la interfaz, sin conocerla.
    public readonly struct LoadingRequested
    {
        public readonly string Message;
        public LoadingRequested(string message) => Message = message;
    }

    /// <summary>El jugador de este equipo recibio dano.</summary>
    public readonly struct DamageTaken { }

    public readonly struct VibrationRequested
    {
        public readonly int Milliseconds;
        public VibrationRequested(int milliseconds) => Milliseconds = milliseconds;
    }
    public readonly struct ServersUnreachable { }
    public readonly struct ReturnToLobbyRequested { }
    public readonly struct OpponentLeft { }
    public readonly struct MatchEntered { }
    public readonly struct CinematicStopRequested { }

    public readonly struct RematchStatusChanged
    {
        public readonly string Text;
        public RematchStatusChanged(string text) => Text = text;
    }

    /// <summary>Los textos y el tono del cierre de la partida, ya resueltos por el modelo.</summary>
    public readonly struct ResultReady
    {
        public readonly string First, Second, Single, Detail;
        public readonly MatchResult Result;
        public readonly bool Party;
        public ResultReady(string first, string second, string single, string detail, MatchResult result, bool party)
        { First = first; Second = second; Single = single; Detail = detail; Result = result; Party = party; }
    }
}
