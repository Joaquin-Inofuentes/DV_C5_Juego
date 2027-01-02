using Redes.Art;
using Redes.Core;
using Redes.Maps;
using Redes.Modes;
using Redes.Photon;
using Redes.Player;
using UnityEngine;
using UnityEngine.UI;
using NetworkPlayer = Redes.Player.NetworkPlayer;

namespace Redes.Views
{
    /// <summary>El clima y lo que tine la pantalla.</summary>
    public class SkyEffects
    {
        private readonly FxDirector _o;

        public SkyEffects(FxDirector owner) => _o = owner;

        /// <summary>La ventisca: aviso, velo gris azulado y copos que cruzan hacia donde empuja.</summary>
        internal void Blizzard()
        {
            MapDirector map = MapDirector.Instance;
            float side = 0f;
            bool warning = false;
            float strength = map != null && _o._match.Phase == MatchPhase.Playing ? map.Storm(out side, out warning) : 0f;
            _o._storm.enabled = strength > 0.01f;
            if (_o._storm.enabled) _o._storm.color = new Color(0.4f, 0.5f, 0.7f, 0.34f * strength);
            bool show = warning || strength > 0f;
            _o._stormText.enabled = show && (!warning || Mathf.Repeat(Time.time, 0.5f) < 0.35f);
            if (show) _o._stormText.text = side > 0f ? (warning ? "!  >>>" : ">>>>>>") : (warning ? "<<<  !" : "<<<<<<");   // hacia donde empuja, sin palabras
            NetworkPlayer me = PlayerRegistry.Local;
            if (strength <= 0f || me == null) return;
            for (int i = 0; i < Mathf.CeilToInt(strength * 4f); i++)
            {
                Vector3 from = me.transform.position + new Vector3(Random.Range(-16f, 16f) - side * 6f, Random.Range(0.5f, 4f), Random.Range(-9f, 12f));
                Fx.Mote(from, new Vector3(side * Random.Range(13f, 20f), -1f, 0f), Color.white, Random.Range(0.22f, 0.5f), 0.9f);
            }
        }

        internal void Screen2()
        {
            NetworkPlayer me = PlayerRegistry.Local;
            _o._hurt = Mathf.Max(0f, _o._hurt - Time.deltaTime / 0.6f);
            float low = FxDirector.Valid(me) && me.Health.IsAlive && me.Health.CurrentHealth < 30 ? 0.3f + Mathf.Sin(Time.time * 6f) * 0.15f : 0f;
            float alpha = SplitScreen.Split ? 0f : Mathf.Max(_o._hurt * _o._hurt, low);
            _o._edge.enabled = alpha > 0.01f;
            if (_o._edge.enabled) _o._edge.color = new Color(0.75f, 0.02f, 0.02f, alpha);

            if (_o._match.Phase != MatchPhase.Finished || Time.time < _o._fireworkAt || me == null) return;
            _o._fireworkAt = Time.time + 0.35f;
            Fx.Firework(me.transform.position + new Vector3(Random.Range(-8f, 8f), Random.Range(3f, 6f), Random.Range(-4f, 6f)));
        }

        /// <summary>Cada ambiente tiene su aire: hojas, brasas, luciernagas, goteras.</summary>
        internal void Weather()
        {
            if (Time.time < _o._ambientAt || PlayerRegistry.Local == null) return;
            _o._ambientAt = Time.time + 0.12f;
            Vector3 at = PlayerRegistry.Local.transform.position + new Vector3(Random.Range(-13f, 13f), Random.Range(0.5f, 5f), Random.Range(-7f, 11f));
            int map = (int)MapDefs.Active;
            string theme = MapCatalog.Is(map) ? MapCatalog.Theme(map).Name : MapDefs.Name(map);
            switch (theme)
            {
                case "CEMENTERIO": Fx.Mote(at, Random.insideUnitSphere * 0.5f, new Color(0.7f, 1f, 0.4f, 0.8f), 0.18f, 2.2f); break;
                case "BOSQUE": Fx.Mote(at + Vector3.up * 3f, new Vector3(1f, -1.4f, 0f), new Color(0.6f, 0.75f, 0.2f, 0.9f), 0.22f, 2.5f); break;
                case "CLOACAS": Fx.Mote(at + Vector3.up * 3f, Vector3.down * 6f, new Color(0.5f, 0.8f, 0.7f, 0.7f), 0.12f, 0.8f); break;
                case "REFINERÍA":
                case "FUNDICIÓN": Fx.Mote(at, new Vector3(0.6f, 1.6f, 0f), new Color(1f, 0.55f, 0.15f, 0.9f), 0.14f, 1.8f); break;
                case "FÁBRICA": Fx.Puff(at, new Color(0.6f, 0.6f, 0.62f, 0.18f), 1.2f, 2f); break;
                case "HOSPITAL":
                case "LAB LÁSER": Fx.Mote(at, Vector3.up * 0.3f, new Color(0.6f, 0.95f, 1f, 0.5f), 0.12f, 1.8f); break;
                case "NEVADA":
                case "LAGO HELADO": Fx.Mote(at + Vector3.up * 3f, new Vector3(0.8f, -1.8f, 0f), new Color(1f, 1f, 1f, 0.9f), 0.14f, 2.4f); break;
                default: Fx.Mote(at, new Vector3(0.5f, 0.1f, 0f), new Color(0.85f, 0.8f, 0.7f, 0.3f), 0.16f, 2f); break;
            }
        }
    }
}
