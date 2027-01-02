using Fusion;
using Redes.Core;
using Redes.Modes;
using Redes.Player;
using NetworkPlayer = Redes.Player.NetworkPlayer;
using UnityEngine;

namespace Redes.Photon
{
    /// <summary>Como vuelve un caido (solo anfitrion): reaparece, toma el lugar de un companero de la IA o lo levantan.</summary>
    public class RescueRules
    {
        private readonly MatchNetworkController _match;

        public RescueRules(MatchNetworkController match) => _match = match;

        public void ReviveFallen()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].Health.IsAlive && all[i].RespawnTimer.Expired(_match.Runner)) Revive(all[i]);
        }

        private const float TakeOverSeconds = 0.15f;   // al instante: solo lo justo para ver la caida
        private readonly float[] _fallenFor = new float[MatchSetup.MaxSoldiers];

        /// <summary>
        /// Una persona caida sigue jugando en el companero manejado por la IA mas cercano: ocupa su lugar y su vida,
        /// y el que queda tirado es el de la IA.
        /// </summary>
        public void TakeOverAllies()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer down = all[i];
                if (down == null || down.IsBot || down.Infected > 0) continue;
                if (down.Health.IsAlive) { _fallenFor[down.Seat] = 0f; continue; }
                _fallenFor[down.Seat] += _match.Runner.DeltaTime;
                if (_fallenFor[down.Seat] < TakeOverSeconds) continue;

                // Solo un bot vivo (nunca otra persona). En SOLOS no hay aliados: sirve cualquier bot.
                NetworkPlayer bot = null;
                float best = float.MaxValue;
                for (int k = 0; k < all.Count; k++)
                {
                    if (all[k] == null || !all[k].IsBot || all[k].Infected > 0 || !all[k].Health.IsAlive) continue;
                    if (MatchSetup.Active != Mode.Solo && !NetworkPlayer.Allied(all[k], down)) continue;
                    float d = (all[k].transform.position - down.transform.position).sqrMagnitude;
                    if (d < best) { best = d; bot = all[k]; }
                }
                if (bot == null) continue;   // sin IA viva: sigue la regla normal del modo

                Vector3 fallen = down.transform.position, there = bot.transform.position;
                int health = bot.Health.CurrentHealth;
                Objectives.Dropped(_match, bot);
                bot.Movement.Place(fallen);
                bot.Health.Vanish();
                if (!MatchSetup.Zombies) bot.RespawnTimer = TickTimer.CreateFromSeconds(_match.Runner, MatchNetworkController.RespawnFor(bot));
                down.RespawnTimer = default;
                down.Reviving = 0f;
                down.Movement.Place(there);
                down.Health.ReviveWith(health);
                RedesLog.Warn(RedesLog.MATCH, $"Soldier {down.Seat} took over AI soldier {bot.Seat} with {health} health");
                _fallenFor[down.Seat] = 0f;
            }
        }

        private const float ReviveRadius = 2.8f, ReviveSeconds = 2.5f;

        /// <summary>Cooperativo: un caido se levanta donde quedo si un companero se le queda al lado.</summary>
        public void ReviveDowned()
        {
            var all = Redes.Player.PlayerRegistry.All;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayer down = all[i];
                if (down == null || down.Infected > 0) continue;
                if (down.Health.IsAlive) { down.Reviving = 0f; continue; }
                bool helped = false;
                for (int k = 0; k < all.Count; k++)
                {
                    if (all[k] == null || all[k].Infected > 0 || !all[k].Health.IsAlive) continue;
                    Vector3 to = all[k].transform.position - down.transform.position;
                    to.y = 0f;
                    if (to.magnitude >= ReviveRadius) continue;
                    helped = true;
                }
                down.Reviving = Mathf.Clamp01(down.Reviving + _match.Runner.DeltaTime / ReviveSeconds * (helped ? 1f : -0.5f));
                if (down.Reviving < 1f) continue;
                down.Reviving = 0f;
                down.Health.Revive(0.5f);
            }
        }

        public void Revive(NetworkPlayer soldier)
        {
            var spawner = _match.Spawner;
            if (spawner == null) return;
            soldier.RespawnTimer = default;
            soldier.Movement.Place(spawner.SpawnPoint(soldier.Seat));
            soldier.Health.Revive();
        }
    }
}
