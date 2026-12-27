using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CutTheRopeDX.Framework.Core;

namespace CutTheRopeDX.GameMain
{
    internal sealed partial class GameScene
    {
        private static readonly HttpClient _aiClient = new HttpClient();
        private float _aiTimer = 0f;
        private bool _aiThinking = false;

        /// <summary>
        /// Chama este método dentro do Update(float delta) do GameScene.
        /// </summary>
        private void AtualizarIA(float delta)
        {
#if !BROWSER
            _aiTimer += delta;
            if (_aiTimer >= 0.8f && !_aiThinking)
            {
                _aiTimer = 0f;
                _ = PedirJogadaIAAsync();
            }
#endif
        }

        private async Task PedirJogadaIAAsync()
        {
            _aiThinking = true;
            try
            {
                var cordas = new List<object>();
                if (bungees != null)
                {
                    for (int i = 0; i < bungees.Count; i++)
                    {
                        var b = bungees[i];
                        if (b != null && b.bungeeAnchor != null && b.tail != null && b.cut == -1)
                        {
                            cordas.Add(new
                            {
                                id = i,
                                x1 = b.bungeeAnchor.pos.x,
                                y1 = b.bungeeAnchor.pos.y,
                                x2 = b.tail.pos.x,
                                y2 = b.tail.pos.y
                            });
                        }
                    }
                }

                var bolhas = new List<object>();
                if (bubbles != null)
                {
                    for (int i = 0; i < bubbles.Count; i++)
                    {
                        var bub = bubbles[i];
                        if (bub != null && !bub.popped)
                        {
                            bolhas.Add(new { id = i, x = bub.x, y = bub.y });
                        }
                    }
                }

                var almofadas = new List<object>();
                if (pumps != null)
                {
                    for (int i = 0; i < pumps.Count; i++)
                    {
                        var p = pumps[i];
                        if (p != null)
                        {
                            almofadas.Add(new { id = i, x = p.x, y = p.y, angulo = p.rotation });
                        }
                    }
                }

                var estado = new
                {
                    doce = star != null ? new { x = star.pos.x, y = star.pos.y } : null,
                    doce_esq = starL != null ? new { x = starL.pos.x, y = starL.pos.y } : null,
                    doce_dir = starR != null ? new { x = starR.pos.x, y = starR.pos.y } : null,
                    om_nom = target != null ? new { x = target.x, y = target.y } : null,
                    cordas,
                    bolhas,
                    almofadas
                };

                var json = JsonSerializer.Serialize(estado);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _aiClient.PostAsync("http://localhost:5000/pensar", content);
                var respString = await response.Content.ReadAsStringAsync();

                using var doc = JsonDocument.Parse(respString);
                string acao = doc.RootElement.GetProperty("acao").GetString() ?? "esperar";
                int id = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetInt32() : -1;

                if (acao == "cortar_corda" && bungees != null && id >= 0 && id < bungees.Count && bungees[id] != null)
                {
                    var g = bungees[id];
                    Cut(null, new Vector(g.bungeeAnchor.pos.x, g.bungeeAnchor.pos.y), new Vector(g.tail.pos.x, g.tail.pos.y), false);
                }
                else if (acao == "rebentar_bolha" && bubbles != null && id >= 0 && id < bubbles.Count && bubbles[id] != null)
                {
                    PopBubble(bubbles[id].x, bubbles[id].y);
                }
                else if (acao == "soprar_almofada" && pumps != null && id >= 0 && id < pumps.Count && pumps[id] != null)
                {
                    OperatePump(pumps[id]);
                }
            }
            catch
            {
                // Ignora se o servidor Python não estiver a correr
            }
            finally
            {
                _aiThinking = false;
            }
        }
    }
}
