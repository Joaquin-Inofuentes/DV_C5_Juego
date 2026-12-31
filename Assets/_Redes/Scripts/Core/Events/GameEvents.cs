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

    /// <summary>El jugador dijo si quiere que se guarden sus datos de uso.</summary>
    public readonly struct ConsentChanged
    {
        public readonly bool Allowed;
        public ConsentChanged(bool allowed) => Allowed = allowed;
    }
}
