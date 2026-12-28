using System;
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
                // 1. Recolher cordas (normais, abelhas, rodas, pistolas, correntes, bombas)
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
                                y2 = b.tail.pos.y,
                                wheel = b.wheel,
                                gun = b.gun,
                                kickable = b.kickable,
                                breakable = b.breakable
                            });
                        }
                    }
                }

                // 2. Recolher bolhas, almofadas, estrelas e perigos
                var bolhas = new List<object>();
                if (bubbles != null)
                {
                    for (int i = 0; i < bubbles.Count; i++)
                        if (bubbles[i] != null && !bubbles[i].popped)
                            bolhas.Add(new { id = i, x = bubbles[i].x, y = bubbles[i].y });
                }

                var almofadas = new List<object>();
                if (pumps != null)
                {
                    for (int i = 0; i < pumps.Count; i++)
                        if (pumps[i] != null)
                            almofadas.Add(new { id = i, x = pumps[i].x, y = pumps[i].y, angulo = pumps[i].rotation });
                }

                var estrelas = new List<object>();
                if (stars != null)
                {
                    for (int i = 0; i < stars.Count; i++)
                        if (stars[i] != null)
                            estrelas.Add(new { x = stars[i].x, y = stars[i].y });
                }

                var picos = new List<object>();
                if (spikes != null)
                {
                    for (int i = 0; i < spikes.Count; i++)
                        if (spikes[i] != null)
                            picos.Add(new { x = spikes[i].x, y = spikes[i].y });
                }

                // 3. Montar o estado completo do nível
                var estado = new
                {
                    doce = star != null ? new { x = star.pos.x, y = star.pos.y } : null,
                    doce_esq = starL != null ? new { x = starL.pos.x, y = starL.pos.y } : null,
                    doce_dir = starR != null ? new { x = starR.pos.x, y = starR.pos.y } : null,
                    om_nom = target != null ? new { x = target.x, y = target.y } : null,
                    estrelas,
                    cordas,
                    bolhas,
                    almofadas,
                    picos,
                    gravidade = gravityButton != null ? new { x = gravityButton.x, y = gravityButton.y } : null
                };

                // 4. Enviar para o cerebro.py
                var json = JsonSerializer.Serialize(estado);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _aiClient.PostAsync("http://localhost:5000/pensar", content);
                var respString = await response.Content.ReadAsStringAsync();

                using var doc = JsonDocument.Parse(respString);
                string acao = doc.RootElement.GetProperty("acao").GetString() ?? "esperar";

                // 5. Executar a ação no motor do jogo
                if (acao == "cortar_corda")
                {
                    int id = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetInt32() : -1;
                    if (bungees != null && id >= 0 && id < bungees.Count && bungees[id] != null)
                    {
                        var g = bungees[id];
                        Cut(null, new Vector(g.bungeeAnchor.pos.x, g.bungeeAnchor.pos.y), new Vector(g.tail.pos.x, g.tail.pos.y), false);
                    }
                }
                else if (acao == "clicar_posicao")
                {
                    float x = doc.RootElement.GetProperty("x").GetSingle();
                    float y = doc.RootElement.GetProperty("y").GetSingle();
                    
                    // Simula um toque/clique real do jogador nas coordenadas escolhidas pela IA
                    OnTouchDown(x, y, 0);
                    OnTouchUp(x, y, 0);
                }
            }
            catch
            {
                // Ignora se o servidor Python estiver desligado
            }
            finally
            {
                _aiThinking = false;
            }
        }
    }
}
