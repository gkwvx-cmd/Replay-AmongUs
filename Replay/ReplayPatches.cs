using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using GkwvxYtMods.Replay;

namespace GkwvxYtMods.Mod
{
    public static class ReplayPatches
    {
        private static GravadorReplaySessao? _gravador;
        private static ManualLogSource? _log;
        private static readonly Dictionary<(Type, string), PropertyInfo?> CachePropriedades = new();
        private static readonly Dictionary<(Type, string), FieldInfo?> CacheCampos = new();
        private static readonly Dictionary<(Type, string), MethodInfo?> CacheMetodos;
        private static readonly List<GameObject> ControlesReplay = new();
        private static readonly float[] VelocidadesReplay = { 0.5f, 1f, 2f, 4f };
        private static string[] _arquivosReplays = Array.Empty<string>();
        private static GameObject? _creditoInicial;
        private static GameObject? _textoTempoReplay;
        private static GameObject? _textoJogadoresReplay;
        private static GameObject? _textoEventosReplay;
        private static GameObject? _controlePlayPause;
        private static GameObject? _controleVelocidade;
        private static FilmeReplay? _filmeSelecionado;
        private static string? _arquivoSelecionado;
        private static ModoReplay _modoReplay;
        private static int _indiceFrameReplay;
        private static int _indiceVelocidadeReplay = 1;
        private static int _paginaReplays;
        private static float _tempoReplayMs;
        private static bool _reproduzindo;
        private static bool _creditosExibidos;
        private static bool _alertouListenersClonados;

        private enum ModoReplay
        {
            Fechado,
            Lista,
            Detalhes,
            Reproducao
        }

        static ReplayPatches()
        {
            CacheMetodos = new Dictionary<(Type, string), MethodInfo?>();
        }

        public static void Inicializar(ManualLogSource log)
        {
            _log = log;
        }

        public static void AplicarPatches(Harmony harmony)
        {
            AplicarPatchSeguro(harmony, "MainMenuManager", "Start", nameof(AoAbrirMenu));
            AplicarPatchSeguro(harmony, "MainMenuManager", "Update", nameof(AoAtualizarMenu));
            AplicarPatchSeguro(harmony, "ShipStatus", "Start", nameof(AoIniciarPartida));
            AplicarPatchSeguro(harmony, "HudManager", "Update", nameof(AoAtualizarHud));
            AplicarPatchSeguro(harmony, "PlayerControl", "MurderPlayer", nameof(AoEliminarJogador));
            AplicarPatchSeguro(harmony, "MeetingHud", "Start", nameof(AoIniciarReuniao));
            AplicarPatchSeguro(harmony, "AmongUsClient", "OnGameEnd", nameof(AoEncerrarPartida));
            AplicarPatchSeguro(harmony, "AmongUsClient", "ExitGame", nameof(AoSairDaPartida));
        }

        private static void AplicarPatchSeguro(Harmony harmony, string nomeTipo, string nomeMetodo, string nomePostfix)
        {
            try
            {
                Type? tipoAlvo = AccessTools.TypeByName(nomeTipo);
                if (tipoAlvo == null)
                {
                    _log?.LogWarning($"[Replay] Tipo não encontrado: {nomeTipo}");
                    return;
                }

                MethodInfo? metodoAlvo = AccessTools.Method(tipoAlvo, nomeMetodo);
                MethodInfo? postfix = AccessTools.Method(typeof(ReplayPatches), nomePostfix);

                if (metodoAlvo == null)
                {
                    _log?.LogWarning($"[Replay] Método não encontrado: {nomeTipo}.{nomeMetodo}");
                    foreach (var metodo in AccessTools.GetDeclaredMethods(tipoAlvo))
                    {
                        if (metodo.Name == nomeMetodo)
                            _log?.LogInfo($"[Replay] Sobrecarga disponível: {metodo}");
                    }
                    return;
                }

                if (postfix == null)
                {
                    _log?.LogError($"[Replay] Postfix não encontrado: {nomePostfix}");
                    return;
                }

                harmony.Patch(metodoAlvo, postfix: new HarmonyMethod(postfix));
                _log?.LogInfo($"[Replay] Hook instalado: {nomeTipo}.{nomeMetodo}");
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Replay] Falha em {nomeTipo}.{nomeMetodo}: {ex}");
            }
        }

        public static void AoIniciarPartida(object __instance)
        {
            try
            {
                string nomeMapa = LerPropriedadeOuCampo(__instance, "name") as string ?? "The Skeld";
                _gravador = new GravadorReplaySessao(mapa: nomeMapa, intervaloMinimoMs: 100);
                _gravador.Iniciar();
                _log?.LogInfo($"[gkwvxYT Replay] Gravação iniciada no mapa: {nomeMapa}");
            }
            catch (Exception ex)
            {
                _log?.LogError($"[gkwvxYT Replay] Erro ao iniciar gravação: {ex}");
            }
        }

        public static void AoAtualizarHud()
        {
            if (_gravador == null || !_gravador.Gravando)
                return;

            try
            {
                Type? tipoPlayerControl = AccessTools.TypeByName("PlayerControl");
                if (tipoPlayerControl == null)
                    return;

                object? allPlayers = AccessTools.Property(tipoPlayerControl, "AllPlayerControls")?.GetValue(null)
                                  ?? AccessTools.Field(tipoPlayerControl, "AllPlayerControls")?.GetValue(null);

                if (allPlayers is not IEnumerable enumerable)
                    return;

                var lista = new List<PosicaoJogador>();
                foreach (object? player in enumerable)
                {
                    if (player == null)
                        continue;

                    object? data = LerPropriedadeOuCampo(player, "Data");
                    if (data == null)
                        continue;

                    byte id = Convert.ToByte(LerPropriedadeOuCampo(player, "PlayerId") ?? 0);
                    string nome = LerPropriedadeOuCampo(data, "PlayerName") as string ?? $"Jogador_{id}";
                    string cor = (LerPropriedadeOuCampo(data, "ColorId") ?? LerPropriedadeOuCampo(data, "DefaultOutfit") ?? "padrao").ToString() ?? "padrao";
                    bool isDead = Convert.ToBoolean(LerPropriedadeOuCampo(data, "IsDead") ?? false);

                    float x = 0f;
                    float y = 0f;
                    object? pos = InvocarMetodoSemParametros(player, "GetTruePosition");
                    if (pos != null)
                    {
                        x = Convert.ToSingle(LerPropriedadeOuCampo(pos, "x") ?? 0f);
                        y = Convert.ToSingle(LerPropriedadeOuCampo(pos, "y") ?? 0f);
                    }

                    lista.Add(new PosicaoJogador
                    {
                        JogadorId = id,
                        Nome = nome,
                        Cor = cor,
                        X = x,
                        Y = y,
                        Vivo = !isDead
                    });
                }

                if (lista.Count > 0)
                    _gravador.CapturarTick(lista);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"[gkwvxYT Replay] Falha ao capturar tick: {ex.Message}");
            }
        }

        public static void AoEliminarJogador(object __instance, object? __0)
        {
            if (_gravador == null || !_gravador.Gravando)
                return;

            try
            {
                object? autorData = LerPropriedadeOuCampo(__instance, "Data");
                object? alvoData = __0 != null ? LerPropriedadeOuCampo(__0, "Data") : null;

                string autor = LerPropriedadeOuCampo(autorData, "PlayerName") as string ?? "Desconhecido";
                string alvo = LerPropriedadeOuCampo(alvoData, "PlayerName") as string ?? "Desconhecido";
                _gravador.RegistrarEvento("eliminacao", autor: autor, alvo: alvo);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"[gkwvxYT Replay] Falha ao registrar eliminação: {ex.Message}");
            }
        }

        public static void AoIniciarReuniao()
        {
            if (_gravador == null || !_gravador.Gravando)
                return;

            _gravador.RegistrarEvento("reuniao_emergencia", detalhe: "Reunião iniciada");
        }

        public static void AoEncerrarPartida()
        {
            SalvarSeEstiverGravando("fim_partida");
        }

        public static void AoSairDaPartida()
        {
            SalvarSeEstiverGravando("saida_partida");
        }

        private static void SalvarSeEstiverGravando(string motivo)
        {
            if (_gravador == null || !_gravador.Gravando)
                return;

            try
            {
                _gravador.RegistrarEvento(motivo);
                string pastaReplays = Path.Combine(Paths.BepInExRootPath, "GkwvxYtReplays");
                var filme = _gravador.FinalizarESalvar(pastaReplays);
                _log?.LogInfo($"[gkwvxYT Replay] Salvo ({filme.Frames.Count} frames) em: {pastaReplays}");
            }
            catch (Exception ex)
            {
                _log?.LogError($"[gkwvxYT Replay] Erro ao salvar replay: {ex}");
            }
            finally
            {
                _gravador = null;
            }
        }


        private static GameObject? _botaoReplay;

        public static void AoAbrirMenu(object __instance)
        {
            try
            {
                if (_botaoReplay != null)
                {
                    ExibirCreditosIniciais(__instance);
                    return;
                }

                var play = LerPropriedadeOuCampo(__instance, "playButton") as PassiveButton;
                if (play == null)
                {
                    _log?.LogWarning("[Replay] PLAY não encontrado.");
                    return;
                }

                _botaoReplay = UnityEngine.Object.Instantiate(play.gameObject);
                _botaoReplay.name = "gkwvxYTReplayButton";
                _botaoReplay.transform.SetParent(play.transform.parent, false);
                _botaoReplay.transform.localPosition =
                    play.transform.localPosition + new Vector3(0f, -0.8f, 0f);

                var botao = _botaoReplay.GetComponent<PassiveButton>();
                if (botao == null) return;

                botao.ChangeButtonText("REPLAY");
                PrepararBotao(botao, AbrirOuFecharListaReplays);

                _log?.LogInfo("[Replay] Botão REPLAY criado.");
                ExibirCreditosIniciais(__instance);
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Replay] Erro no botão: {ex}");
            }
        }

        public static void AoAtualizarMenu()
        {
            if (_modoReplay != ModoReplay.Reproducao || !_reproduzindo || _filmeSelecionado == null)
                return;

            var frames = _filmeSelecionado.Frames;
            if (frames.Count == 0)
                return;

            _tempoReplayMs += Time.deltaTime * 1000f * VelocidadesReplay[_indiceVelocidadeReplay];
            bool frameAlterado = false;
            while (_indiceFrameReplay + 1 < frames.Count
                   && frames[_indiceFrameReplay + 1].TempoMs <= _tempoReplayMs)
            {
                _indiceFrameReplay++;
                frameAlterado = true;
            }

            if (_indiceFrameReplay >= frames.Count - 1
                && _tempoReplayMs >= frames[frames.Count - 1].TempoMs)
            {
                _tempoReplayMs = frames[frames.Count - 1].TempoMs;
                _reproduzindo = false;
                frameAlterado = true;
            }

            if (frameAlterado)
                AtualizarTelaReproducao();
        }

        private static void AbrirOuFecharListaReplays()
        {
            if (_modoReplay == ModoReplay.Fechado)
                AbrirListaReplays();
            else
                FecharTelaReplay();
        }

        private static void AbrirListaReplays()
        {
            try
            {
                string pasta = Path.Combine(Paths.BepInExRootPath, "GkwvxYtReplays");
                Directory.CreateDirectory(pasta);
                _arquivosReplays = Directory.GetFiles(pasta, "*.ndjson")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToArray();
                _paginaReplays = 0;
                ExibirPaginaReplays();
            }
            catch (Exception ex)
            {
                _log?.LogError($"[Replay] Falha ao abrir a lista de partidas: {ex}");
            }
        }

        private static void ExibirPaginaReplays()
        {
            LimparControlesReplay();
            _filmeSelecionado = null;
            _arquivoSelecionado = null;
            _modoReplay = ModoReplay.Lista;
            if (_creditoInicial != null)
                _creditoInicial.SetActive(false);

            _log?.LogInfo($"[Replay] {_arquivosReplays.Length} replay(s) encontrado(s).");
            if (_arquivosReplays.Length == 0)
            {
                CriarBotaoTela("Nenhuma partida gravada", 2.5f, 0.2f);
            }
            else
            {
                const int itensPorPagina = 6;
                int totalPaginas = (_arquivosReplays.Length + itensPorPagina - 1) / itensPorPagina;
                int inicio = _paginaReplays * itensPorPagina;
                int fim = Math.Min(inicio + itensPorPagina, _arquivosReplays.Length);
                for (int i = inicio; i < fim; i++)
                {
                    string arquivo = _arquivosReplays[i];
                    string nome = Path.GetFileNameWithoutExtension(arquivo);
                    string texto = $"{i + 1}. {nome}";
                    if (texto.Length > 30)
                        texto = texto.Substring(0, 27) + "...";

                    CriarBotaoTela(texto, 2.5f, 0.8f - (i - inicio) * 0.6f,
                        () => AbrirDetalhesReplay(arquivo));
                }

                CriarBotaoTela($"PÁGINA {_paginaReplays + 1}/{totalPaginas}", 2.5f, -2.9f);
                if (_paginaReplays > 0)
                    CriarBotaoTela("ANTERIOR", 1.5f, -3.6f, () => MudarPaginaReplays(-1));
                if (_paginaReplays + 1 < totalPaginas)
                    CriarBotaoTela("PRÓXIMA", 4.9f, -3.6f, () => MudarPaginaReplays(1));
            }

            CriarBotaoTela("VOLTAR", 2.5f, -3.6f, FecharTelaReplay);
        }

        private static void MudarPaginaReplays(int deslocamento)
        {
            const int itensPorPagina = 6;
            int totalPaginas = Math.Max(1, (_arquivosReplays.Length + itensPorPagina - 1) / itensPorPagina);
            _paginaReplays = Math.Max(0, Math.Min(totalPaginas - 1, _paginaReplays + deslocamento));
            ExibirPaginaReplays();
        }

        private static void AbrirDetalhesReplay(string arquivo)
        {
            _arquivoSelecionado = arquivo;
            try
            {
                _filmeSelecionado = NdjsonReplayStorage.Carregar(arquivo);
                _arquivoSelecionado = arquivo;
                _modoReplay = ModoReplay.Detalhes;
                LimparControlesReplay();
                if (_creditoInicial != null)
                    _creditoInicial.SetActive(false);

                long duracaoMs = _filmeSelecionado.Frames.Count == 0
                    ? 0
                    : _filmeSelecionado.Frames[_filmeSelecionado.Frames.Count - 1].TempoMs;
                int jogadores = _filmeSelecionado.Frames
                    .SelectMany(frame => frame.Jogadores ?? new List<PosicaoJogador>())
                    .Select(jogador => jogador.JogadorId)
                    .Distinct()
                    .Count();
                int eventos = _filmeSelecionado.Frames
                    .Sum(frame => (frame.Eventos ?? new List<EventoReplay>()).Count);

                CriarBotaoTela($"Partida: {_filmeSelecionado.Cabecalho.Mapa}", 2.5f, 0.8f);
                CriarBotaoTela($"Duração: {FormatarTempo(duracaoMs)} | Jogadores: {jogadores}", 2.5f, 0.2f);
                CriarBotaoTela($"Frames: {_filmeSelecionado.Frames.Count} | Eventos: {eventos}", 2.5f, -0.4f);
                CriarBotaoTela("ASSISTIR", 2.5f, -1.2f, IniciarReproducao);
                CriarBotaoTela("VOLTAR À LISTA", 2.5f, -1.9f, ExibirPaginaReplays);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"[Replay] Não foi possível carregar '{Path.GetFileName(arquivo)}': {ex.Message}");
                LimparControlesReplay();
                _modoReplay = ModoReplay.Detalhes;
                if (_creditoInicial != null)
                    _creditoInicial.SetActive(false);
                CriarBotaoTela("Arquivo de replay inválido", 2.5f, 0.2f);
                CriarBotaoTela("VOLTAR À LISTA", 2.5f, -0.5f, ExibirPaginaReplays);
            }
        }

        private static void IniciarReproducao()
        {
            if (_filmeSelecionado == null || _filmeSelecionado.Frames.Count == 0)
            {
                _log?.LogWarning("[Replay] A gravação selecionada não contém frames para reproduzir.");
                return;
            }

            _modoReplay = ModoReplay.Reproducao;
            _indiceFrameReplay = 0;
            _indiceVelocidadeReplay = 1;
            _tempoReplayMs = _filmeSelecionado.Frames[0].TempoMs;
            _reproduzindo = true;
            LimparControlesReplay();
            if (_creditoInicial != null)
                _creditoInicial.SetActive(false);

            _textoTempoReplay = CriarBotaoTela(string.Empty, 2.5f, 1.0f);
            _textoJogadoresReplay = CriarBotaoTela(string.Empty, 2.5f, 0.3f);
            _textoEventosReplay = CriarBotaoTela(string.Empty, 2.5f, -0.4f);
            CriarBotaoTela("ANTERIOR", 1.5f, -1.3f, () => MoverFrame(-1));
            _controlePlayPause = CriarBotaoTela("PAUSAR", 3.2f, -1.3f, AlternarReproducao);
            CriarBotaoTela("PRÓXIMO", 4.9f, -1.3f, () => MoverFrame(1));
            _controleVelocidade = CriarBotaoTela("VELOCIDADE 1x", 2.5f, -2.0f, AlternarVelocidade);
            CriarBotaoTela("VOLTAR", 2.5f, -2.7f, AbrirDetalhesSelecionado);
            AtualizarTelaReproducao();
        }

        private static void AbrirDetalhesSelecionado()
        {
            if (!string.IsNullOrEmpty(_arquivoSelecionado))
                AbrirDetalhesReplay(_arquivoSelecionado);
        }

        private static void MoverFrame(int deslocamento)
        {
            if (_filmeSelecionado == null || _filmeSelecionado.Frames.Count == 0)
                return;

            _reproduzindo = false;
            _indiceFrameReplay = Math.Max(0, Math.Min(
                _filmeSelecionado.Frames.Count - 1,
                _indiceFrameReplay + deslocamento));
            _tempoReplayMs = _filmeSelecionado.Frames[_indiceFrameReplay].TempoMs;
            AtualizarTelaReproducao();
        }

        private static void AlternarReproducao()
        {
            if (_filmeSelecionado == null || _filmeSelecionado.Frames.Count == 0)
                return;

            if (_indiceFrameReplay >= _filmeSelecionado.Frames.Count - 1)
            {
                _indiceFrameReplay = 0;
                _tempoReplayMs = _filmeSelecionado.Frames[0].TempoMs;
            }

            _reproduzindo = !_reproduzindo;
            AtualizarControleReproducao();
        }

        private static void AlternarVelocidade()
        {
            _indiceVelocidadeReplay = (_indiceVelocidadeReplay + 1) % VelocidadesReplay.Length;
            AtualizarTextoBotao(_controleVelocidade,
                $"VELOCIDADE {VelocidadesReplay[_indiceVelocidadeReplay]:0.0}x");
        }

        private static void AtualizarTelaReproducao()
        {
            if (_filmeSelecionado == null || _filmeSelecionado.Frames.Count == 0)
                return;

            int indice = Math.Max(0, Math.Min(_indiceFrameReplay, _filmeSelecionado.Frames.Count - 1));
            FrameReplay frame = _filmeSelecionado.Frames[indice];
            FrameReplay proximoFrame = _filmeSelecionado.Frames[Math.Min(indice + 1, _filmeSelecionado.Frames.Count - 1)];
            long duracao = _filmeSelecionado.Frames[_filmeSelecionado.Frames.Count - 1].TempoMs;
            AtualizarTextoBotao(_textoTempoReplay,
                $"{FormatarTempo((long)_tempoReplayMs)} / {FormatarTempo(duracao)}   {(_reproduzindo ? "REPRODUZINDO" : "PAUSADO")}");

            long inicioFrameMs = frame.TempoMs;
            long fimFrameMs = proximoFrame.TempoMs;
            float proporcao = fimFrameMs <= inicioFrameMs
                ? 0f
                : Math.Max(0f, Math.Min(1f, (_tempoReplayMs - inicioFrameMs) / (fimFrameMs - inicioFrameMs)));
            string jogadores = string.Join(" | ", (frame.Jogadores ?? new List<PosicaoJogador>())
                .Take(3)
                .Select(j =>
                {
                    PosicaoJogador? seguinte = (proximoFrame.Jogadores ?? new List<PosicaoJogador>())
                        .FirstOrDefault(outro => outro.JogadorId == j.JogadorId);
                    float x = seguinte == null ? j.X : j.X + (seguinte.X - j.X) * proporcao;
                    float y = seguinte == null ? j.Y : j.Y + (seguinte.Y - j.Y) * proporcao;
                    return $"{j.Nome} ({x:0.0}, {y:0.0}){(j.Vivo ? "" : " [eliminado]")}";
                }));
            if (frame.Jogadores != null && frame.Jogadores.Count > 3)
                jogadores += $" | +{frame.Jogadores.Count - 3}";
            AtualizarTextoBotao(_textoJogadoresReplay,
                string.IsNullOrEmpty(jogadores) ? "Nenhum jogador neste frame" : jogadores);

            string eventos = string.Join(" | ", (frame.Eventos ?? new List<EventoReplay>())
                .Take(2)
                .Select(e => $"{e.Nome}: {e.Autor ?? "-"} -> {e.Alvo ?? "-"}"));
            AtualizarTextoBotao(_textoEventosReplay,
                string.IsNullOrEmpty(eventos) ? "Sem evento neste frame" : eventos);
            AtualizarControleReproducao();
        }

        private static void AtualizarControleReproducao()
        {
            AtualizarTextoBotao(_controlePlayPause, _reproduzindo ? "PAUSAR" : "PLAY");
        }

        private static void FecharTelaReplay()
        {
            _reproduzindo = false;
            _modoReplay = ModoReplay.Fechado;
            _filmeSelecionado = null;
            _arquivoSelecionado = null;
            LimparControlesReplay();
            if (_creditoInicial != null)
                _creditoInicial.SetActive(true);
        }

        private static void LimparControlesReplay()
        {
            foreach (GameObject controle in ControlesReplay)
            {
                if (controle != null)
                    UnityEngine.Object.Destroy(controle);
            }

            ControlesReplay.Clear();
            _textoTempoReplay = null;
            _textoJogadoresReplay = null;
            _textoEventosReplay = null;
            _controlePlayPause = null;
            _controleVelocidade = null;
        }

        private static GameObject? CriarBotaoTela(string texto, float deslocamentoX, float deslocamentoY, Action? aoClicar = null)
        {
            if (_botaoReplay == null)
                return null;

            var clone = UnityEngine.Object.Instantiate(_botaoReplay);
            clone.name = aoClicar == null ? "gkwvxYTReplayUi" : "gkwvxYTReplayAction";
            clone.transform.SetParent(_botaoReplay.transform.parent, false);
            clone.transform.localPosition = _botaoReplay.transform.localPosition
                + new Vector3(deslocamentoX, deslocamentoY, 0f);

            var botao = clone.GetComponent<PassiveButton>();
            if (botao == null)
            {
                UnityEngine.Object.Destroy(clone);
                return null;
            }

            botao.ChangeButtonText(texto);
            if (aoClicar == null)
            {
                botao.enabled = false;
            }
            else
            {
                PrepararBotao(botao, aoClicar);
            }

            ControlesReplay.Add(clone);
            return clone;
        }

        private static void PrepararBotao(PassiveButton botao, Action aoClicar)
        {
            RemoverListenersDeCliqueCopiados(botao);
            botao.AddOnClickListeners(
                Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(aoClicar));
        }

        private static void RemoverListenersDeCliqueCopiados(PassiveButton botao)
        {
            bool removeuListeners = false;
            for (Type? tipo = botao.GetType(); tipo != null; tipo = tipo.BaseType)
            {
                foreach (FieldInfo campo in tipo.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!campo.Name.Contains("click", StringComparison.OrdinalIgnoreCase))
                        continue;

                    object? evento = campo.GetValue(botao);
                    if (evento == null)
                        continue;

                    MethodInfo? remover = AccessTools.Method(evento.GetType(), "RemoveAllListeners");
                    if (remover == null)
                        continue;

                    remover.Invoke(evento, null);
                    removeuListeners = true;
                }
            }

            if (!removeuListeners && !_alertouListenersClonados)
            {
                _log?.LogWarning("[Replay] Não foi possível limpar os listeners herdados do botão clonado.");
                _alertouListenersClonados = true;
            }
        }

        private static void AtualizarTextoBotao(GameObject? objeto, string texto)
        {
            if (objeto == null)
                return;

            objeto.GetComponent<PassiveButton>()?.ChangeButtonText(texto);
        }

        private static string FormatarTempo(long tempoMs)
        {
            TimeSpan tempo = TimeSpan.FromMilliseconds(Math.Max(0, tempoMs));
            return tempo.TotalHours >= 1
                ? $"{(int)tempo.TotalHours:00}:{tempo.Minutes:00}:{tempo.Seconds:00}"
                : $"{tempo.Minutes:00}:{tempo.Seconds:00}";
        }

        private static void ExibirCreditosIniciais(object menu)
        {
            if (_creditosExibidos || _creditoInicial != null)
                return;

            var play = LerPropriedadeOuCampo(menu, "playButton") as PassiveButton;
            if (play == null)
                return;

            try
            {
                _creditoInicial = UnityEngine.Object.Instantiate(play.gameObject);
                _creditoInicial.name = "gkwvxYTReplayCredits";
                _creditoInicial.transform.SetParent(play.transform.parent, false);
                _creditoInicial.transform.localPosition =
                    play.transform.localPosition + new Vector3(2.5f, -2.2f, 0f);

                var texto = _creditoInicial.GetComponent<PassiveButton>();
                if (texto == null)
                {
                    UnityEngine.Object.Destroy(_creditoInicial);
                    _creditoInicial = null;
                    return;
                }

                texto.ChangeButtonText("Um mod feito por gkwvxYT\nhttps://youtube.com/@gkwvxYT");
                RemoverListenersDeCliqueCopiados(texto);
                texto.enabled = false;
                _creditosExibidos = true;
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"[Replay] Não foi possível exibir os créditos iniciais: {ex.Message}");
                if (_creditoInicial != null)
                    UnityEngine.Object.Destroy(_creditoInicial);
                _creditoInicial = null;
            }
        }

        private static object? LerPropriedadeOuCampo(object? obj, string nome)
        {
            if (obj == null)
                return null;

            Type t = obj.GetType();
            var chave = (t, nome);
            if (!CachePropriedades.TryGetValue(chave, out PropertyInfo? prop))
                CachePropriedades[chave] = prop = AccessTools.Property(t, nome);
            if (prop != null)
                return prop.GetValue(obj);

            if (!CacheCampos.TryGetValue(chave, out FieldInfo? field))
                CacheCampos[chave] = field = AccessTools.Field(t, nome);
            if (field != null)
                return field.GetValue(obj);

            return null;
        }

        private static object? InvocarMetodoSemParametros(object? obj, string nomeMetodo)
        {
            if (obj == null)
                return null;

            var chave = (obj.GetType(), nomeMetodo);
            if (!CacheMetodos.TryGetValue(chave, out MethodInfo? metodo))
                CacheMetodos[chave] = metodo = AccessTools.Method(obj.GetType(), nomeMetodo, Type.EmptyTypes);
            return metodo?.Invoke(obj, null);
        }
    }
}
