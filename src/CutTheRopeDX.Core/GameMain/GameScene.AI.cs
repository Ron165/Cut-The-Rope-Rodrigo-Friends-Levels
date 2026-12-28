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
        private static readonly HttpClient _aiClient = new();
        private float _aiTimer;
        private bool _aiThinking;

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
                // 1. Doces (suporta 1 doce, 2 meios-doces ou vários doces)
                var listaDoces = new List<object>();
                if (candies != null)
                {
                    for (int i = 0; i < candies.Count; i++)
                    {
                        var c = candies[i];
                        if (c != null)
                        {
                            listaDoces.Add(new
                            {
                                id = i,
                                x = c.pos.x,
                                y = c.pos.y,
                                tem_bolha = c.bubble != null
                            });
                        }
                    }
                }

                // 2. Om Noms (targets)
                var listaOmNoms = new List<object>();
                if (targets != null)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        var t = targets[i];
                        if (t != null)
                        {
                            listaOmNoms.Add(new { id = i, x = t.x, y = t.y });
                        }
                    }
                }

                // 3. Cordas (normais, abelhas, rodas, pistolas, correntes, bombas)
                var cordas = new List<object>();
                if (bungees != null)
                {
                    for (int i = 0; i < bungees.Count; i++)
                    {
                        var g = bungees[i];
                        if (g != null && g.rope != null && g.rope.cut == -1)
                        {
                            cordas.Add(new
                            {
                                id = i,
                                ganchoX = g.x,
                                ganchoY = g.y,
                                doceX = g.rope.tail != null ? g.rope.tail.pos.x : g.x,
                                doceY = g.rope.tail != null ? g.rope.tail.pos.y : g.y,
                                wheel = g.wheel != null,
                                gun = g.gun,
                                kickable = g.kickable,
                                breakable = g.breakable
                            });
                        }
                    }
                }

                // 4. Almofadas, Estrelas, Picos, Vapores, Foguetes, Braços e Esteiras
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

                var vapores = new List<object>();
                if (tubes != null)
                {
                    for (int i = 0; i < tubes.Count; i++)
                        if (tubes[i] != null)
                            vapores.Add(new { id = i, x = tubes[i].x, y = tubes[i].y });
                }

                var foguetes = new List<object>();
                if (rockets != null)
                {
                    for (int i = 0; i < rockets.Count; i++)
                        if (rockets[i] != null)
                            foguetes.Add(new { id = i, x = rockets[i].x, y = rockets[i].y, angulo = rockets[i].rotation });
                }

                var maos = new List<object>();
                if (hands != null)
                {
                    for (int i = 0; i < hands.Count; i++)
                        if (hands[i] != null)
                            maos.Add(new { id = i, x = hands[i].x, y = hands[i].y });
                }

                var lanternas = new List<object>();
                if (Lantern.allLanterns != null)
                {
                    for (int i = 0; i < Lantern.allLanterns.Count; i++)
                        if (Lantern.allLanterns[i] != null)
                            lanternas.Add(new { id = i, x = Lantern.allLanterns[i].x, y = Lantern.allLanterns[i].y });
                }

                // 5. Montar JSON e enviar ao cerebro.py
                var estado = new
                {
                    doces = listaDoces,
                    om_noms = listaOmNoms,
                    estrelas,
                    cordas,
                    almofadas,
                    vapores,
                    foguetes,
                    maos,
                    lanternas,
                    picos,
                    tem_agua = waterLayer != null
                };

                var json = JsonSerializer.Serialize(estado);
                var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _aiClient.PostAsync("http://localhost:5000/pensar", content);
                var respString = await response.Content.ReadAsStringAsync();

                using var doc = JsonDocument.Parse(respString);
                string acao = doc.RootElement.GetProperty("acao").GetString() ?? "esperar";

                // 6. Executar a ação através do sistema oficial de toque do jogo!
                if (acao == "cortar_corda")
                {
                    int id = doc.RootElement.TryGetProperty("id", out var idProp) ? idProp.GetInt32() : -1;
                    if (bungees != null && id >= 0 && id < bungees.Count && bungees[id]?.rope != null)
                    {
                        var g = bungees[id];
                        float midX = (g.x + (g.rope.tail != null ? g.rope.tail.pos.x : g.x)) / 2f;
                        float midY = (g.y + (g.rope.tail != null ? g.rope.tail.pos.y : g.y)) / 2f;

                        // Simula um deslize do dedo a atravessar o meio da corda
                        float sx1 = camera.WorldToScreenX(midX - 25f);
                        float sy1 = camera.WorldToScreenY(midY);
                        float sx2 = camera.WorldToScreenX(midX + 25f);
                        float sy2 = camera.WorldToScreenY(midY);

                        TouchDownWithIndex(sx1, sy1, 0);
                        TouchMoveWithIndex(sx2, sy2, 0);
                        TouchUpWithIndex(sx2, sy2, 0);
                    }
                }
                else if (acao == "clicar_posicao")
                {
                    float wx = doc.RootElement.GetProperty("x").GetSingle();
                    float wy = doc.RootElement.GetProperty("y").GetSingle();

                    // Converte coordenadas do mundo para o ecrã e chama o toque oficial do Cut the Rope DX!
                    // Isto ativa automaticamente: bolhas, almofadas, lanternas, fantasmas, gravidade,
                    // pausa temporal, vapor, foguetes, braços mecânicos, pistolas, rodas, rato e água!
                    float sx = camera.WorldToScreenX(wx);
                    float sy = camera.WorldToScreenY(wy);

                    TouchDownWithIndex(sx, sy, 0);
                    TouchUpWithIndex(sx, sy, 0);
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
