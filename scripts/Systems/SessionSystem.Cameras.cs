using Godot;
using System.Linq;

/// <summary>Las cámaras en la partida: con quién se comparten, cómo suenan y cómo avisan.</summary>
public partial class SessionSystem
{
    public CameraSystem Cameras { get; private set; }

    /// <summary>Lo que señala sitios del mapa va debajo del reloj, el menú y el marcador final.</summary>
    private void UnderHud(Node overlay)
    {
        GetNode("UI").AddChild(overlay);
        GetNode("UI").MoveChild(overlay, 0);
    }

    private void SetUpCameras()
    {
        Cameras = new CameraSystem { Name = "Cameras", Sight = Netcode.Sight, ViewTick = () => Netcode.ViewTick, Viewed = () => Viewed, Players = () => Players, Clarity = at => ClarityAt(at, 0) };
        Cameras.Field.TeamOf = id => FindPlayer(id)?.Team ?? 0;
        GetNode("World").AddChild(Cameras);
        Netcode.Cameras = Cameras;
        Netcode.KeepsCamera = owner => Mode.KeepsCamera(owner);
        Cameras.Launched += camera => Sound.PlayAt("smoke_throw", camera.From);
        Cameras.Landed += camera => Sound.PlayAt("camera_set", camera.Position);
        Cameras.Beeped += camera => Sound.PlayAt("camera_beep", camera.Position);
        Cameras.Broke += camera =>
        {
            if (NetworkUtils.IsServer() && FindPlayer(camera.Owner) is { } owner) owner.Gadgets = owner.Gadgets.EndEffect(Gadget.Camera, Mode.BackIfEnds(Gadget.Camera, Netcode.Tick));
            if (LocalPlayer == null) return;
            if (camera.Owner == LocalPlayer.PeerId)
            {
                Sound.Play("camera_break");
                _hud.ShowMessage("Han roto tu cámara");
            }
            else Sound.PlayAt("camera_break", camera.Position);
        };
        Cameras.Spotted += _ => Sound.Play("camera_alert");
        UnderHud(new CameraAlert { Name = "CameraAlert", Cameras = Cameras, Taken = () => _hud.Written });
    }
}
