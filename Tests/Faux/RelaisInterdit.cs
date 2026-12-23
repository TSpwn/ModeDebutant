using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ModeDebutant.Tests {

    /// <summary>
    /// Un faux relais internet : il refuse toutes les demandes et retient
    /// l'adresse demandée. Les tests peuvent ainsi vérifier « le plugin a
    /// VOULU envoyer une alerte », sans que rien ne quitte l'ordinateur.
    /// </summary>
    internal sealed class RelaisInterdit : IWebProxy {
        private readonly TcpListener ecoute = new TcpListener(IPAddress.Loopback, 0);
        private readonly Uri adresse;

        /// <summary>Les adresses demandées, par exemple « ntfy.sh:443 ».</summary>
        public ConcurrentQueue<string> Demandes { get; } = new ConcurrentQueue<string>();

        public RelaisInterdit() {
            ecoute.Start();
            adresse = new Uri("http://127.0.0.1:" + ((IPEndPoint)ecoute.LocalEndpoint).Port);
            _ = Task.Run(Ecouter);
        }

        public ICredentials Credentials { get; set; }
        public Uri GetProxy(Uri destination) => adresse;
        public bool IsBypassed(Uri host) => false;

        private async Task Ecouter() {
            while (true) {
                TcpClient client;
                try { client = await ecoute.AcceptTcpClientAsync(); } catch { return; }
                _ = Task.Run(() => Refuser(client));
            }
        }

        private void Refuser(TcpClient client) {
            try {
                using (client) {
                    var flux = client.GetStream();
                    var lecture = new StreamReader(flux, Encoding.ASCII);
                    // « CONNECT ntfy.sh:443 HTTP/1.1 », puis des lignes jusqu'à une ligne vide
                    string premiere = lecture.ReadLine() ?? "";
                    var morceaux = premiere.Split(' ');
                    if (morceaux.Length > 1) { Demandes.Enqueue(morceaux[1]); }
                    while (!string.IsNullOrEmpty(lecture.ReadLine())) { }
                    byte[] refus = Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    flux.Write(refus, 0, refus.Length);
                }
            } catch { /* le client a raccroché : sans importance */ }
        }
    }
}
