using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Daybreak.Chess;

internal sealed record ComputerOpponent(int Rating, Side Human, string Executable);

internal static class EngineOpponent
{
    private static readonly HttpClient Downloads = new() { Timeout = TimeSpan.FromMinutes(4) };
    private static readonly EngineAsset Stockfish = new(
        "stockfish-19.exe",
        "https://github.com/official-stockfish/Stockfish/releases/download/sf_19/stockfish-windows-x86-64-universal.zip",
        "45BC8E4969147DB9C2EB533810637994619BFF0EACC81CCFD9854394901BCBD0",
        "3C8BF1F9EA66A09350A40DF4F632288285AC206D99F33AB5842C408FC30B48A7",
        "stockfish/stockfish-windows-x86-64-universal.exe");
    private static readonly EngineAsset Fairy = new(
        "fairy-stockfish-14.exe",
        "https://github.com/fairy-stockfish/Fairy-Stockfish/releases/download/fairy_sf_14/fairy-stockfish_x86-64.exe",
        "28D5C18FD7352D66800D13E1FDD57BA7D64D95C38D93642FD12CBD89E9D0ED73");

    public static string Name(Variant variant) => variant == Variant.Crazyhouse ? "Fairy-Stockfish" : "Stockfish";

    public static async Task<string> PrepareAsync(Variant variant, CancellationToken cancellation)
    {
        EngineAsset asset = variant == Variant.Crazyhouse ? Fairy : Stockfish;
        string bundled = Path.Combine(AppContext.BaseDirectory, "engines", asset.FileName);
        if (File.Exists(bundled) && await HasHashAsync(bundled, asset.BinaryHash, cancellation))
            return bundled;

        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Daybreak", "engines");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, asset.FileName);
        if (File.Exists(path) && await HasHashAsync(path, asset.BinaryHash, cancellation))
            return path;

        string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N"));
        string executable = temporary + ".exe";
        try
        {
            using var response = await Downloads.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancellation);
            response.EnsureSuccessStatusCode();
            const long sizeLimit = 100 * 1024 * 1024;
            if (response.Content.Headers.ContentLength is > sizeLimit)
                throw new InvalidDataException("Engine download exceeded the expected size.");
            string downloaded = asset.ArchiveEntry is null ? executable : temporary;
            await using (Stream input = await response.Content.ReadAsStreamAsync(cancellation))
            await using (FileStream output = File.Create(downloaded))
            {
                var buffer = new byte[64 * 1024];
                int read;
                while ((read = await input.ReadAsync(buffer, cancellation)) != 0)
                {
                    if (output.Length + read > sizeLimit)
                        throw new InvalidDataException("Engine download exceeded the expected size.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
                }
            }
            if (asset.ArchiveEntry is not null)
            {
                if (!await HasHashAsync(temporary, asset.ArchiveHash!, cancellation))
                    throw new InvalidDataException("Engine archive checksum did not match.");
                using ZipArchive archive = ZipFile.OpenRead(temporary);
                ZipArchiveEntry entry = archive.GetEntry(asset.ArchiveEntry) ??
                    throw new InvalidDataException("Engine executable was missing from the archive.");
                await using Stream input = entry.Open();
                await using FileStream output = File.Create(executable);
                await input.CopyToAsync(output, cancellation);
            }
            if (!await HasHashAsync(executable, asset.BinaryHash, cancellation))
                throw new InvalidDataException("Engine executable checksum did not match.");
            File.Move(executable, path, overwrite: true);
            return path;
        }
        finally
        {
            TryDelete(temporary);
            TryDelete(executable);
        }
    }

    private static async Task<bool> HasHashAsync(string path, string expected, CancellationToken cancellation)
    {
        await using FileStream file = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(file, cancellation)) == expected;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public static async Task<Move> ChooseMoveAsync(ComputerOpponent opponent, Position position,
        IReadOnlyList<Move> legal, int ply, int budget, CancellationToken cancellation, string? positionCommand = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        CancellationToken token = deadline.Token;
        using var engine = new Process
        {
            StartInfo = new ProcessStartInfo(opponent.Executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true
            }
        };
        if (!engine.Start())
            throw new InvalidOperationException("The chess engine did not start.");

        try
        {
            await SendAsync(engine, "uci", token);
            await ReadUntilAsync(engine, "uciok", token);
            int rating = opponent.Rating;
            int threads = rating >= 2400 ? Math.Clamp(Environment.ProcessorCount / 2, 1, 4) : 1;
            await SendAsync(engine, $"setoption name Threads value {threads}", token);
            await SendAsync(engine, $"setoption name Hash value {(rating >= 2400 ? 64 : 16)}", token);
            bool fairy = position.Variant == Variant.Crazyhouse;
            if (fairy)
                await SendAsync(engine, "setoption name UCI_Variant value crazyhouse", token);
            if (position.Variant == Variant.Chess960)
                await SendAsync(engine, "setoption name UCI_Chess960 value true", token);

            int minimum = fairy ? 500 : 1320;
            int maximum = fairy ? 2850 : 3190;
            if (rating >= 3000)
            {
                await SendAsync(engine, "setoption name UCI_LimitStrength value false", token);
                await SendAsync(engine, "setoption name Skill Level value 20", token);
            }
            else if (rating >= minimum && rating <= maximum)
            {
                await SendAsync(engine, "setoption name UCI_LimitStrength value true", token);
                await SendAsync(engine, $"setoption name UCI_Elo value {rating}", token);
            }
            else if (rating < minimum)
            {
                await SendAsync(engine, $"setoption name Skill Level value {(fairy ? -20 : 0)}", token);
            }
            await SendAsync(engine, "isready", token);
            await ReadUntilAsync(engine, "readyok", token);
            await SendAsync(engine, positionCommand ?? $"position fen {position.ToFen(ply)}", token);
            string depth = rating < minimum ? $" depth {2 + rating * 5 / minimum}" : "";
            await SendAsync(engine, $"go movetime {budget}{depth}", token);
            string answer = await ReadUntilAsync(engine, "bestmove ", token);
            string uci = answer.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];
            foreach (Move move in legal)
            {
                if (!string.Equals(position.ToUci(move), uci, StringComparison.OrdinalIgnoreCase))
                    continue;
                // Below the engine's supported rating, increase the frequency of legal blunders.
                int blunderPercent = Math.Max(0, (minimum - rating) * 96 / minimum);
                return Random.Shared.Next(100) < blunderPercent ? legal[Random.Shared.Next(legal.Count)] : move;
            }
            throw new InvalidDataException("The engine did not return a legal move.");
        }
        finally
        {
            if (!engine.HasExited)
            {
                try { engine.Kill(); }
                catch (InvalidOperationException) { }
                await engine.WaitForExitAsync();
            }
        }
    }

    private static async Task SendAsync(Process engine, string command, CancellationToken cancellation)
    {
        await engine.StandardInput.WriteLineAsync(command.AsMemory(), cancellation);
        await engine.StandardInput.FlushAsync(cancellation);
    }

    private static async Task<string> ReadUntilAsync(Process engine, string prefix, CancellationToken cancellation)
    {
        while (await engine.StandardOutput.ReadLineAsync(cancellation) is { } line)
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
                return line;
        }
        throw new EndOfStreamException("The chess engine closed unexpectedly.");
    }

    private sealed record EngineAsset(string FileName, string Url, string BinaryHash,
        string? ArchiveHash = null, string? ArchiveEntry = null);
}
