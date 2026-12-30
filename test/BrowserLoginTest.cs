namespace ZombieBox.Tests
{
    using GdUnit4;
    using System;
    using System.Linq;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using static GdUnit4.Assertions;

    [TestSuite]
    public class BrowserLoginTest
    {
        /// <summary>Hace de navegador: contesta lo que se le diga a la dirección a la que Google volvería.</summary>
        private static async Task<(BrowserLogin.Answer Answer, string Challenge)> Login(Func<string, string, string[]> answers)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var http = new HttpClient();
            string challenge = "";
            Task visits = null;
            Task<BrowserLogin.Answer> login = BrowserLogin.Ask("juego", url =>
            {
                var query = new Uri(url).Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
                challenge = query["code_challenge"];
                visits = Task.Run(async () => { foreach (string visit in answers(query["redirect_uri"], query["state"])) await http.GetAsync(visit); });
            }, limit.Token);
            try { return (await login.ConfigureAwait(false), challenge); }
            finally { await visits.ConfigureAwait(false); }
        }

        [TestCase]
        public async Task OnlyTheRightAnswerCounts()
        {
            var (answer, challenge) = await Login((back, state) => new[] { $"{back}/favicon.ico", $"{back}/?code=malo&state=otro", $"{back}/?state={state}&code=4%2Fbueno" });
            AssertThat(answer.Code).IsEqual("4/bueno");
            string expected = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(answer.Verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            AssertThat(challenge).IsEqual(expected);
        }

        [TestCase]
        public async Task SayingNoIsExplained()
        {
            string said = "";
            try { await Login((back, state) => new[] { $"{back}/?error=access_denied&state={state}" }); }
            catch (InvalidOperationException e) { said = e.Message; }
            AssertThat(said).Contains("Google");
        }
    }
}
