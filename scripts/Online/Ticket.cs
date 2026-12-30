using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>
/// Pase con el que la sala deja entrar a un jugador en un servidor de partida: quién es, en qué equipo
/// va y qué logros tiene. Lo firma el backend (src/tickets.ts), así que nadie puede escribirse uno.
/// </summary>
public class Ticket
{
    public string User { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>La partida para la que vale.</summary>
    public string Room { get; set; } = "";
    /// <summary>1, 2 o 0 si le da igual.</summary>
    public int Team { get; set; }
    public List<string> Achievements { get; set; } = new();
    public long Expires { get; set; }

    /// <summary>Null si no es auténtico, ha caducado o es de otra partida.</summary>
    public static Ticket Read(string text, string secret, string room, long now)
    {
        string[] parts = text.Split('.');
        if (parts.Length != 2 || string.IsNullOrEmpty(secret)) return null;
        try
        {
            byte[] expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(parts[0]));
            if (!CryptographicOperations.FixedTimeEquals(expected, Decode(parts[1]))) return null;
            var ticket = JsonSerializer.Deserialize<Ticket>(Decode(parts[0]), Online.Json);
            return ticket.Room == room && ticket.Expires > now ? ticket : null;
        }
        catch (Exception e) when (e is FormatException or JsonException) { return null; }
    }

    private static byte[] Decode(string base64Url)
    {
        string text = base64Url.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='));
    }

    public bool Has(string achievement) => achievement == null || Achievements.Contains(achievement);
}
