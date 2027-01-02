using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// La revancha, y volver a entrar con la misma cuenta sin haber cerrado la conexión anterior, que es lo que
/// pasa si se cae la red. El pase es el propio nombre: así no hace falta backend.
/// </summary>
public partial class IntegrationProbe
{
    private async Task ReturnServer()
    {
        Network.ReadTicket = text => new Ticket { User = text, Name = text };
        await Until("empieza la partida", () => Session != null && State == GameState.Playing);
        // Una cámara suya justo antes de acabar, sin tiempo de que la rompan.
        await Until("queda un segundo", () => Session.GameState.SecondsLeft == 1 && Session.Players.Any(p => p.PeerId > 0), MatchTimeout);
        void Place() => Session.Cameras.Throw(Session.Players.First(p => p.PeerId > 0), 0, 60, Session.Netcode.Tick, Session.Netcode.Tick);
        void Again(SpyCamera camera) { if (camera.Owner > 0 && State == GameState.Playing) Callable.From(Place).CallDeferred(); } // si se la rompen, otra
        Session.Cameras.Broke += Again;
        Place();
        await Until("acaba", () => State == GameState.GameOver);
        Session.Cameras.Broke -= Again;
        int entered = 1, most = 0;
        bool emptied = false;
        Multiplayer.PeerConnected += _ => entered++;
        void Look()
        {
            if (entered > 3) return;
            most = Mathf.Max(most, Session.Players.Count(p => p.PeerId > 0 && !p.IsQueuedForDeletion()));
            emptied |= State == GameState.WaitingToStart;
            // Quieto entre bots, lo matarían antes de poder gastar los aparatos.
            if (Session.Players.FirstOrDefault(p => p.PeerId > 0) is { IsAlive: true } person) person.Health = Player.MaxHealth;
        }
        GetTree().PhysicsFrame += Look;
        await Until("vuelve a entrar dos veces", () => entered >= 3, 90);
        await Seconds(1);
        Check("nunca hay dos personajes suyos", most == 1);
        Check("la partida sigue mientras vuelve", !emptied && State == GameState.Playing);
        Check("quedan él y los bots", Session.Players.Count() == LaunchOptions.Bots && Network.Tickets.Count == 1);
        entered = 4;
        await Until("si al final no entra, la partida se acaba", () => State == GameState.WaitingToStart && Network.Tickets.Count == 0);
    }

    private async Task ReturnClient()
    {
        await Until("veo el menú", () => Menu != null);
        PlayerSettings.Gadgets = GadgetSlots.Full(Gadget.Smoke, Gadget.Flash);
        var open = new List<MultiplayerPeer>(); // sin cerrar: para el servidor siguen ahí
        void Enter()
        {
            open.Add(Multiplayer.MultiplayerPeer);
            Network.StartClient("127.0.0.1", LaunchOptions.Port, "Ana");
        }
        async Task Throw(int slot)
        {
            // Un comando puede perderse, y caído no se lanza nada. Lo que queda baja en cuanto se lanza; cuándo vuelve lo dice el servidor.
            for (int i = 0; i < 40 && Me.Gadgets.Back(slot) == 0; i++)
            {
                bool now = true;
                Me.Input.Controls = new Puppet(_ =>
                {
                    var state = new ControlState { Aim = Vector2.Right, Holding = slot, Distance = 60, Throw = now };
                    now = false;
                    return state;
                });
                await Seconds(0.5);
            }
            Check($"gasto el hueco {slot}", Me.Gadgets.Left(slot) == 0 && Me.Gadgets.Back(slot) > 0);
        }
        static IEnumerable<Loadout> Mains() => Enumerable.Range(0, LoadoutScreen.Catalog.Length).Where(i => LoadoutScreen.Catalog[i].Selectable).Select(Loadout.WithPistol);
        bool Playing() => Session != null && State == GameState.Playing && Me is { IsAlive: true };

        Enter();
        await Until("entro con mis dos aparatos", () => Playing() && Me.Gadgets.Left(1) > 0 && Me.Gadgets.Left(2) > 0);
        await Until("acaba con mi cámara puesta", () => State == GameState.GameOver, MatchTimeout);
        Check("la tengo", Session.Cameras.Field.All.Any(c => c.Owner == Me.PeerId));
        int over = Session.GameState.RoundStart;
        Session.RequestRestart();
        await Until("empieza la revancha", Playing);
        Check("sé desde cuándo", Session.GameState.RoundStart > over && over > 0);
        Check("de la partida anterior no queda nada", Session.Cameras.Field.All.All(c => c.OnTick - GadgetRules.FlightTicks > Session.GameState.RoundStart)
            && !Session.Gadgets.Smokes.Any(s => s.IsBefore(Session.GameState.RoundStart)));

        await Until("me los devuelven", () => Me.Gadgets.Left(1) > 0 && Me.Gadgets.Left(2) > 0);
        await Throw(1);
        await Throw(2);
        int first = Me.Gadgets.Back(1), second = Me.Gadgets.Back(2), everyone = Session.Players.Count();
        foreach (bool twice in new[] { false, true })
        {
            int before = Me.PeerId;
            // Con otra principal y otro aparato. Aparece antes de que el servidor lo sepa.
            Loadout main = PlayerSettings.Loadout = Mains().First(l => l != Me.Weapons.Carried && l != Loadout.Default);
            PlayerSettings.Gadgets = GadgetSlots.Full(twice ? Gadget.Smoke : Gadget.Camera, Gadget.Flash);
            Enter();
            if (twice)
            {
                await Seconds(0.1);
                Enter(); // esta vez, antes de haber acabado de entrar
            }
            await Until("vuelvo a estar dentro", () => Session != null && State == GameState.Playing && Me != null && Me.PeerId != before && Me.Gadgets.First == PlayerSettings.Gadgets.First && Me.Gadgets.Back(2) != 0);
            Check("sigo esperando lo que me faltaba", Me.Gadgets.Left(1) == 0 && Me.Gadgets.Left(2) == 0 && Me.Gadgets.Back(1) == first && Me.Gadgets.Back(2) == second);
            await Until("entro con lo que he elegido", () => Me.Weapons.Carried == main, 2);
            // Ya dentro, elegir otra espera a la siguiente vida.
            int life = Me.Life;
            PlayerSettings.Loadout = Mains().First(l => l != main);
            Session.SendChoices();
            await Seconds(0.7);
            Check("no cambio de principal a mitad de vida", Me.Life != life || Me.Weapons.Carried == main);
            await Until("no he dejado a nadie atrás", () => Session.Players.Count() == everyone && Session.Players.Count(p => p.PeerId > 0) == 1, 5);
            await Seconds(1);
        }
        // Y una última vez en la que no acaba de entrar.
        ((SceneMultiplayer)Multiplayer).AuthCallback = Callable.From<int, byte[]>((_, _) => { });
        Enter();
        await Seconds(1);
    }
}
