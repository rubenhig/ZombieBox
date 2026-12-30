using GdUnit4;
using System;
using System.Security.Cryptography;
using System.Text;
using static GdUnit4.Assertions;

namespace ZombieBox.Test
{
    [TestSuite]
    public class TicketTest
    {
        private const string Secret = "secreto";

        private static string Encode(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Sign(string json, string secret = Secret)
        {
            string body = Encode(Encoding.UTF8.GetBytes(json));
            return $"{body}.{Encode(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)))}";
        }

        private const string Json = "{\"user\":\"u1\",\"name\":\"Íñigo\",\"room\":\"A-1\",\"team\":2,\"achievements\":[\"far\"],\"expires\":100}";

        [TestCase]
        public void AGoodTicketIsRead()
        {
            Ticket t = Ticket.Read(Sign(Json), Secret, "A-1", 99);
            AssertThat(t.User).IsEqual("u1");
            AssertThat(t.Name).IsEqual("Íñigo");
            AssertThat(t.Team).IsEqual(2);
            AssertThat(t.Has("far") && t.Has(null) && !t.Has("streak")).IsTrue();
        }

        [TestCase]
        public void ABadTicketIsRefused()
        {
            string good = Sign(Json);
            AssertThat(Ticket.Read(good, Secret, "A-1", 100)).IsNull(); // caducado
            AssertThat(Ticket.Read(good, Secret, "A-2", 99)).IsNull(); // de otra partida
            AssertThat(Ticket.Read(Sign(Json, "otro"), Secret, "A-1", 99)).IsNull();
            AssertThat(Ticket.Read(Sign(Json.Replace("u1", "u2")).Split('.')[0] + "." + good.Split('.')[1], Secret, "A-1", 99)).IsNull();
            AssertThat(Ticket.Read(good, "", "A-1", 99)).IsNull(); // un servidor sin secreto no acepta a nadie
            foreach (string junk in new[] { "", ".", "a.b", "%%.%%", good + ".x" }) AssertThat(Ticket.Read(junk, Secret, "A-1", 99)).IsNull();
        }
    }
}
