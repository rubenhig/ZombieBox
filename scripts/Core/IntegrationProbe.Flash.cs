using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class IntegrationProbe
{
    /// <summary>La cegadora: de espaldas no ciega, de frente sí, y cómo se ve. Lo usa tools/smoke.sh con PROBE=screens-flash.</summary>
    private async Task FlashScreens()
    {
        (PlayerSettings.Keys, PlayerSettings.SwapMouse) = (KeyMap.Default, false);
        PlayerSettings.Keys.Apply();
        await Until("veo el menú", () => Menu != null);
        Connect("Ana");
        await Until("juego", () => Me != null && State == GameState.Playing && Me.Gadgets.Left(2) > 0, 60);
        Check("la segunda es la cegadora", Me.Gadgets[2] == Gadget.Flash);
        await Seconds(1);
        Session.GetNode("UI").FindChildren("*", "", true, false).OfType<Crosshair>().First().Modulate = Colors.Transparent;
        FlashSystem flashes = Session.Gadgets.Flashes;
        Vector2 ahead = (Session.Level.Bounds.Value.GetCenter() - Me.Position).Normalized();
        ControlState state = new() { Aim = ahead, Holding = 2, Distance = 180 };
        Me.Input.Controls = new Puppet(_ =>
        {
            ControlState now = state;
            state.Throw = false; // una sola vez
            return now;
        });
        bool Blind() => flashes.Blindness.Strength > 0;
        bool Mine(Func<Flash, bool> which) => flashes.All.Any(f => f.IsMine && which(f));
        float Now() => Session.Netcode.Tick;
        // Con el PC cargado, el servidor puede descartar el comando por llegar tarde: se repite.
        async Task Throw()
        {
            ulong asked = 0;
            await Until("la lanza", () =>
            {
                if (Mine(_ => true)) return true;
                if (Time.GetTicksMsec() - asked > 1500) (state.Holding, state.Throw, asked) = (2, true, Time.GetTicksMsec());
                return false;
            }, 15);
            state.Holding = 0;
        }

        await Seconds(0.3);
        await Shot("cegadora-apuntar");
        await Seconds(0.5);
        await Throw();
        state.Aim = -ahead;
        await Until("estalla a mi espalda", () => Mine(f => Now() >= f.PopTick));
        await Seconds(0.3);
        Check("de espaldas no me ciega", !Blind());
        await Until("se va", () => !Mine(_ => true));

        (state.Aim, state.Holding) = (ahead, 2);
        await Seconds(0.3);
        await Throw();
        await Until("está en el suelo", () => Mine(f => Now() >= f.LandTick + 8));
        await Shot("cegadora-suelo");
        await Until("de frente me ciega", Blind, 3);
        await Until("del todo", () => flashes.Blindness.Strength == 1, 1);
        await Shot("cegadora-cegado");
        await Until("la pantalla se va aclarando", () => flashes.Blindness.Strength is > 0 and < 0.6f, 4);
        await Shot("cegadora-recuperandose");
        await Until("y vuelvo a ver", () => !Blind(), 3);

        // Los demás ven quién está cegado. Se lanza delante de él o detrás, por turnos, que no se sabe hacia dónde mira, y se mira a otro lado.
        int next = 0, throws = 0;
        var legs = new BotControls(peaceful: false);
        Me.Input.Controls = new Puppet(me =>
        {
            Player rival = Session.Players.Where(p => p != me && p.Visible && p.IsAlive).MinBy(p => p.Position.DistanceTo(me.Position));
            if (rival == null) return new ControlState { Move = legs.Read(me).Move, Aim = Vector2.Down };
            Vector2 to = rival.Position - me.Position;
            bool now = Session.Netcode.Tick >= next && to.Length() < 400;
            if (now) next = Session.Netcode.Tick + 200;
            return new ControlState { Aim = now ? to : -to, Holding = now ? 2 : 0, Distance = now && throws++ % 2 == 0 ? to.Length() / 2 : to.Length() + 120, Throw = now };
        });
        await Until("se ve a otro cegado", () => !Blind() && flashes.BlindedPlayers.Any(), 40);
        await Shot("cegadora-otro");
        Check("no recibo de más", Session.Netcode.Stats.Leaks == 0);
    }
}
