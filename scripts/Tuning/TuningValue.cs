using System;
using System.Collections.Generic;

/// <summary>Un valor que se puede cambiar con la partida en marcha.</summary>
public record TuningValue(string Key, string Group, string Label, float Min, float Max, float Step, Func<float> Get, Action<float> Set)
{
    public static List<TuningValue> All(WeaponData[] weapons)
    {
        GameSettings s = GameSettings.Current;
        var all = new List<TuningValue>
        {
            new("speed", "General", "Velocidad (px/s)", 100, 450, 10, () => s.PlayerSpeed, v => s.PlayerSpeed = v),
            new("respawn", "General", "Reaparición (s)", 0.5f, 10, 0.5f, () => s.RespawnSeconds, v => s.RespawnSeconds = v),
            new("zoom", "General", "Zoom de cámara", 0.6f, 2, 0.05f, () => s.CameraZoom, v => s.CameraZoom = v),
            new("vision", "General", "Campo de visión (°)", 90, 360, 10, () => s.VisionDegrees, v => s.VisionDegrees = v),
            new("near", "General", "Con menos de 360°, se nota detrás hasta (px)", 0, 500, 10, () => s.VisionNear, v => s.VisionNear = v),
            new("dash.distance", "Impulso (prueba)", "Distancia (px)", 60, 200, 5, () => s.DashDistance, v => s.DashDistance = v),
            new("dash.time", "Impulso (prueba)", "Duración (s)", 0.1f, 0.3f, 0.01f, () => s.DashSeconds, v => s.DashSeconds = v),
            new("dash.corner", "Impulso (prueba)", "Esquina que rodea (px)", 0, 40, 4, () => s.DashCorner, v => s.DashCorner = v),
            new("dash.cooldown", "Impulso (prueba)", "Espera (s)", 1, 15, 0.5f, () => s.DashCooldown, v => s.DashCooldown = v),
            new("dash.landing", "Impulso (prueba)", "Frenada al caer (s)", 0, 1, 0.05f, () => s.DashLandingSeconds, v => s.DashLandingSeconds = v),
            new("dash.landingpace", "Impulso (prueba)", "Velocidad en la frenada (parte)", 0.1f, 1, 0.05f, () => s.DashLandingShare, v => s.DashLandingShare = v),
            new("dash.noise", "Impulso (prueba)", "Se oye hasta (px)", 0, 1100, 50, () => s.DashNoise, v => s.DashNoise = v),
            new("aim.speed", "Apuntar", "Velocidad (parte)", 0.2f, 1, 0.05f, () => s.AimSpeedShare, v => s.AimSpeedShare = v),
            new("aim.spread", "Apuntar", "Dispersión (parte)", 0, 1, 0.05f, () => s.AimSpreadShare, v => s.AimSpreadShare = v),
            new("aim.time", "Apuntar", "Lo que tarda en entrar (s)", 0.05f, 0.25f, 0.05f, () => s.AimSeconds, v => s.AimSeconds = v),
        };
        for (int i = 0; i < weapons.Length; i++)
        {
            WeaponData w = weapons[i];
            void Add(string key, string label, float min, float max, float step, Func<float> get, Action<float> set) =>
                all.Add(new TuningValue($"weapon{i}.{key}", w.DisplayName, label, min, max, step, get, set));
            Add("damage", "Daño", 1, 200, 1, () => w.Damage, v => w.Damage = (int)v);
            if (w.Pellets > 1) Add("pellets", "Proyectiles", 1, 16, 1, () => w.Pellets, v => w.Pellets = (int)v);
            Add("rate", "Disparos por segundo", 0.5f, 15, 0.1f, () => w.ShotsPerSecond, v => w.ShotsPerSecond = v);
            Add("bullet", "Velocidad de bala", 300, 2400, 10, () => w.BulletSpeed, v => w.BulletSpeed = v);
            Add("spread", "Dispersión quieto (°)", 0, 20, 0.5f, () => w.SpreadDegrees, v => w.SpreadDegrees = v);
            Add("moving", "Dispersión extra andando (°)", 0, 25, 0.5f, () => w.MovingSpreadDegrees, v => w.MovingSpreadDegrees = v);
            Add("aim", "Lo que gana al apuntar (parte)", 0, 1, 0.05f, () => w.AimGain, v => w.AimGain = v);
            Add("reach", "Vista de más al apuntar (px)", 0, 500, 10, () => w.AimReach, v => w.AimReach = v);
            if (w.FiringSpeedShare < 1) Add("pace", "Velocidad al disparar (parte)", 0.1f, 0.95f, 0.05f, () => w.FiringSpeedShare, v => w.FiringSpeedShare = v);
            Add("magazine", "Balas por cargador", 1, 100, 1, () => w.MagazineSize, v => w.MagazineSize = (int)v);
            Add("reload", "Recarga (s)", 0.2f, 5, 0.1f, () => w.ReloadSeconds, v => w.ReloadSeconds = v);
        }
        return all;
    }
}
