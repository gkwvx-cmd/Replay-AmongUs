using System;
using System.IO;
using GkwvxYtMods.Replay;
using Xunit;

namespace GkwvxYtReplay.Tests;

public sealed class ReplayStorageTests
{
    [Fact]
    public void Salvar_ReplacesDestinationOnlyAfterReplayIsWrittenSuccessfully()
    {
        string directory = CreateTempDir();
        try
        {
            string path = Path.Combine(directory, "match.ndjson");
            File.WriteAllText(path, "existing replay");

            var replay = new FilmeReplay();
            Assert.Throws<InvalidOperationException>(
                () => NdjsonReplayStorage.Salvar(path, replay, maxBytes: 1));

            Assert.Equal("existing replay", File.ReadAllText(path));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Salvar_WritesReplayAsUtf8NdjsonWithinByteLimit()
    {
        string directory = CreateTempDir();
        try
        {
            string path = Path.Combine(directory, "match.ndjson");
            var replay = Program.CriarPartidaSintetica();

            NdjsonReplayStorage.Salvar(path, replay);

            string[] lines = File.ReadAllLines(path);
            Assert.Equal(replay.Frames.Count + 1, lines.Length);
            Assert.Equal("cabecalho", System.Text.Json.JsonDocument.Parse(lines[0])
                .RootElement.GetProperty("tipo").GetString());
            Assert.Equal(replay.Frames.Count, NdjsonReplayStorage.Carregar(path).Frames.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FinalizarESalvar_SanitizesMatchIdAndCreatesUniqueFile()
    {
        string directory = CreateTempDir();
        try
        {
            var first = new GravadorReplaySessao("Skeld", "../../replay");
            first.Iniciar();
            first.FinalizarESalvar(directory);

            var second = new GravadorReplaySessao("Skeld", "../../replay");
            second.Iniciar();
            second.FinalizarESalvar(directory);

            string[] files = Directory.GetFiles(directory, "*.ndjson");
            Assert.Equal(2, files.Length);
            Assert.All(files, file => Assert.Equal(
                Path.GetFullPath(directory),
                Path.GetDirectoryName(Path.GetFullPath(file))));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateTempDir()
    {
        string path = Path.Combine(Path.GetTempPath(), "gkwvxyt_storage_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
