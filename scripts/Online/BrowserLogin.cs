using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Entrar con Google: abre el navegador y espera la respuesta en este mismo ordenador. Lo que llega es un
/// código de un solo uso, que sin Verifier no sirve; el backend lo cambia por la cuenta.
/// </summary>
public class BrowserLogin
{
    public record Answer(string Code, string Verifier, string Redirect);

    private static string Random() => Url64(RandomNumberGenerator.GetBytes(32));
    private static string Url64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <param name="open">Abre una dirección en el navegador.</param>
    public static async Task<Answer> Ask(string clientId, Action<string> open, CancellationToken cancel)
    {
        string verifier = Random(), state = Random();
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            string redirect = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
            var query = new Dictionary<string, string>
            {
                ["client_id"] = clientId, ["redirect_uri"] = redirect, ["response_type"] = "code", ["scope"] = "openid email profile",
                ["code_challenge"] = Url64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), ["code_challenge_method"] = "S256",
                ["state"] = state, ["prompt"] = "select_account",
            };
            open("https://accounts.google.com/o/oauth2/v2/auth?" + string.Join("&", query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}")));
            while (true)
            {
                using TcpClient browser = await listener.AcceptTcpClientAsync(cancel);
                Dictionary<string, string> said = await Read(browser, cancel);
                // Cualquier otra cosa que llame a este puerto (el icono de la página, otro programa) no cuenta.
                if (said.GetValueOrDefault("state") != state)
                {
                    await Reply(browser, "404 Not Found", "", cancel);
                    continue;
                }
                bool ok = said.TryGetValue("code", out string code);
                await Reply(browser, "200 OK", ok ? "Listo. Ya puedes volver a ZombieBox." : "No has entrado. Puedes volver a ZombieBox.", cancel);
                return ok ? new Answer(code, verifier, redirect) : throw new InvalidOperationException("No se ha entrado con Google.");
            }
        }
        finally { listener.Stop(); }
    }

    /// <summary>Lo que trae la dirección pedida: GET /?code=...&amp;state=... HTTP/1.1</summary>
    private static async Task<Dictionary<string, string>> Read(TcpClient browser, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        var found = new Dictionary<string, string>();
        try
        {
            var buffer = new byte[8192];
            int length = 0;
            while (length < buffer.Length && !Encoding.ASCII.GetString(buffer, 0, length).Contains("\r\n\r\n"))
            {
                int read = await browser.GetStream().ReadAsync(buffer.AsMemory(length), limit.Token);
                if (read == 0) break;
                length += read;
            }
            string path = Encoding.ASCII.GetString(buffer, 0, length).Split('\n')[0].Split(' ').ElementAtOrDefault(1) ?? "";
            foreach (string pair in path[(path.IndexOf('?') + 1)..].Split('&'))
                if (pair.Split('=', 2) is [var key, var value]) found[key] = Uri.UnescapeDataString(value);
        }
        catch (Exception e) when (e is IOException || e is OperationCanceledException && !cancel.IsCancellationRequested) { }
        return found;
    }

    private static async Task Reply(TcpClient browser, string status, string text, CancellationToken cancel)
    {
        byte[] body = Encoding.UTF8.GetBytes($"<!doctype html><meta charset=utf-8><title>ZombieBox</title><body style=\"background:#0a0d12;color:#ffc857;font:700 28px sans-serif;display:grid;place-items:center;height:100vh;margin:0\">{text}");
        byte[] head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        try
        {
            await browser.GetStream().WriteAsync(head, cancel);
            await browser.GetStream().WriteAsync(body, cancel);
        }
        catch (IOException) { } // el navegador ya se ha ido
    }
}
