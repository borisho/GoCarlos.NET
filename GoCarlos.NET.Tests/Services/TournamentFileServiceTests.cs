// Copyright (C) 2023 Boris Dovčík
// This file is part of GoCarlos.NET.
//
// GoCarlos.NET is free software: you can redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the
// Free Software Foundation, either version 3, or (at your option) any
// later version.
//
// GoCarlos.NET is distributed in the hope that it will be useful, but
// WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along
// with GoCarlos.NET. If not, see <https://www.gnu.org/licenses/>.

using GoCarlos.NET.Models;
using GoCarlos.NET.Models.Enums;
using GoCarlos.NET.Persistence;
using GoCarlos.NET.Services.Impl;

namespace GoCarlos.NET.Tests.Services;

public sealed class TournamentFileServiceTests : IDisposable
{
    private readonly string _directory;
    private readonly string _filePath;

    public TournamentFileServiceTests()
    {
        _directory = Path.Combine(Path.GetTempPath(), "GoCarlosTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _filePath = Path.Combine(_directory, "tournament.json");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Load_ReadsUtf8FileWithOrWithoutBom(bool withBom)
    {
        TournamentFileService service = new();
        Tournament original = new(3) { Name = "Turnaj Dovčík – Žilina" };
        string json = TournamentPersistence.Serialize(original);
        await File.WriteAllTextAsync(_filePath, json, new System.Text.UTF8Encoding(withBom));

        Tournament loaded = await service.LoadTournamentAsync(_filePath, null, CancellationToken.None);

        Assert.Equal("Turnaj Dovčík – Žilina", loaded.Name);
    }

    [Fact]
    public async Task Load_ContentAfterTournament_Throws()
    {
        TournamentFileService service = new();
        string json = TournamentPersistence.Serialize(new Tournament(3));
        await File.WriteAllTextAsync(_filePath, json + "{}");

        await Assert.ThrowsAnyAsync<Newtonsoft.Json.JsonException>(
            () => service.LoadTournamentAsync(_filePath, null, CancellationToken.None));
    }

    [Fact]
    public async Task Save_WritesSameJsonAsSerialize_AsUtf8WithoutBom()
    {
        Tournament original = new(3) { Name = "Turnaj Dovčík – Žilina" };

        await new TournamentFileService().SaveTournamentAsync(original, _filePath, null, CancellationToken.None);

        byte[] written = await File.ReadAllBytesAsync(_filePath);
        Assert.Equal(new System.Text.UTF8Encoding(false).GetBytes(TournamentPersistence.Serialize(original)), written);
    }

    [Fact]
    public async Task Load_ReadThatNeverReturns_IsAbortedByCancel()
    {
        // A pipe that never sends data stands in for a read that hangs (network share, cloud file).
        string pipeName = "GoCarlosTests_" + Guid.NewGuid().ToString("N");
        using System.IO.Pipes.NamedPipeServerStream server = new(pipeName, System.IO.Pipes.PipeDirection.Out, 1,
            System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous);
        Task connected = server.WaitForConnectionAsync();

        using var cts = new CancellationTokenSource();
        Task<Tournament> load = new TournamentFileService().LoadTournamentAsync(@"\\.\pipe\" + pipeName, null, cts.Token);
        await connected;
        await Task.Delay(100);
        cts.Cancel();

        using var timeoutCts = new CancellationTokenSource();
        Task finished = await Task.WhenAny(load, Task.Delay(TimeSpan.FromSeconds(10), timeoutCts.Token));
        timeoutCts.Cancel();

        Assert.Same(load, finished);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
    }

    [Fact]
    public async Task Load_CalculatesDerivedCriteria()
    {
        TournamentFileService service = new();
        Tournament original = new(2) { CurrentRound = 1 };
        Player alice = TestExtensions.CreatePlayer("Alice", "Player", 2);
        Player bob = TestExtensions.CreatePlayer("Bob", "Player", 2);
        original.Players.Add(alice);
        original.Players.Add(bob);
        foreach (Round round in original.Rounds)
        {
            round.AddPlayer(alice);
            round.AddPlayer(bob);
        }

        Pairing pairing = Assert.IsType<Pairing>(original.Rounds[0].AddPairing(alice, bob, 0, true, false));
        pairing.Result = pairing.Black.Equals(alice) ? Result.BLACK_WON : Result.WHITE_WON;
        new CriteriaCalculator().Calculate(original, original.CriteriaRound);

        await service.SaveTournamentAsync(original, _filePath, null, CancellationToken.None);
        Tournament loaded = await service.LoadTournamentAsync(_filePath, null, CancellationToken.None);

        foreach (Player expected in original.Players)
        {
            Player actual = Assert.Single(loaded.Players, p => p.Equals(expected));
            Assert.Equal(expected.Points, actual.Points);
            Assert.Equal(expected.Score, actual.Score);
            Assert.Equal(expected.ScoreX, actual.ScoreX);
            Assert.Equal(expected.SOS, actual.SOS);
            Assert.Equal(expected.SOSOS, actual.SOSOS);
            Assert.Equal(expected.SODOS, actual.SODOS);
            Assert.Equal(expected.Place, actual.Place);
            Assert.Equal(expected.SharedPlace, actual.SharedPlace);
        }

        Assert.Equal(1, Assert.Single(loaded.Players, p => p.Equals(alice)).Place);
    }

    [Fact]
    public async Task Load_StaleAutomaticTopBarRecalculatesFromBottomBar()
    {
        TournamentFileService service = new();
        Tournament original = new(2) { BottomGroupBar = 5m, TopGroupBar = 0m };
        Player top = TestExtensions.CreatePlayer("Top", "Player", 2);
        top.Group = Group.TopGroup;
        original.Players.Add(top);
        foreach (Round round in original.Rounds)
            round.AddPlayer(top);

        await service.SaveTournamentAsync(original, _filePath, null, CancellationToken.None);
        Tournament loaded = await service.LoadTournamentAsync(_filePath, null, CancellationToken.None);

        Assert.Equal(6m, loaded.TopGroupBar);
        Assert.Equal(7m, Assert.Single(loaded.Players).Score);
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsThroughRealFile()
    {
        TournamentFileService service = new();
        Tournament original = new(3) { Name = "Cup" };

        await service.SaveTournamentAsync(original, _filePath, null, CancellationToken.None);
        Assert.True(File.Exists(_filePath));

        Tournament? loaded = await service.LoadTournamentAsync(_filePath, null, CancellationToken.None);

        Assert.NotNull(loaded);
        Assert.Equal("Cup", loaded.Name);
        Assert.Equal(3, loaded.NumberOfRounds);
    }

    [Fact]
    public async Task Save_CancelledRightBeforeWrite_DoesNotWriteFile()
    {
        using CancellationTokenSource cts = new();
        TournamentFileService service = new();

        // ProgressBeforeWrite is reported after the service's own cancellation check,
        // so only the token passed to the write can stop it.
        IProgress<int> progress = new SyncProgress(value =>
        {
            if (value == TournamentFileService.ProgressAtQuarter * 3) cts.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, progress, cts.Token));

        Assert.False(File.Exists(_filePath));
    }

    [Fact]
    public async Task Save_CancelledRightBeforeWrite_KeepsExistingFileUnchanged()
    {
        const string existing = "existing content";
        await File.WriteAllTextAsync(_filePath, existing);
        using CancellationTokenSource cts = new();
        TournamentFileService service = new();
        IProgress<int> progress = new SyncProgress(value =>
        {
            if (value == TournamentFileService.ProgressAtQuarter * 3) cts.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, progress, cts.Token));

        Assert.Equal(existing, await File.ReadAllTextAsync(_filePath));
    }

    [Fact]
    public async Task Save_InterruptedHalfwayThroughWrite_KeepsExistingFileAndLeavesNoTempFile()
    {
        const string existing = "previous save";
        await File.WriteAllTextAsync(_filePath, existing);
        using CancellationTokenSource cts = new();

        // Simulates a write that has written part of the data when the user presses Cancel
        // (or the 30-second timeout fires).
        TournamentFileService service = new(
            async (path, content, token) =>
            {
                await File.WriteAllBytesAsync(path, content[..(content.Length / 2)], CancellationToken.None);
                cts.Cancel();
                token.ThrowIfCancellationRequested();
            });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, null, cts.Token));

        Assert.Equal(existing, await File.ReadAllTextAsync(_filePath));
        Assert.Equal([_filePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Save_WriteFails_KeepsExistingFileAndLeavesNoTempFile()
    {
        const string existing = "previous save";
        await File.WriteAllTextAsync(_filePath, existing);
        TournamentFileService service = new(
            async (path, content, _) =>
            {
                await File.WriteAllBytesAsync(path, content[..10], _);
                throw new IOException("Disk is full");
            });

        await Assert.ThrowsAsync<IOException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, null, CancellationToken.None));

        Assert.Equal(existing, await File.ReadAllTextAsync(_filePath));
        Assert.Equal([_filePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Save_OverwritesExistingFileAndLeavesNoTempFile()
    {
        await File.WriteAllTextAsync(_filePath, "previous save");
        TournamentFileService service = new();

        await service.SaveTournamentAsync(new Tournament(3) { Name = "New" }, _filePath, null, CancellationToken.None);

        Tournament? loaded = await service.LoadTournamentAsync(_filePath, null, CancellationToken.None);
        Assert.Equal("New", loaded?.Name);
        Assert.Equal([_filePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task Load_CancelledRightBeforeRead_Throws()
    {
        TournamentFileService service = new();
        await service.SaveTournamentAsync(new Tournament(3), _filePath, null, CancellationToken.None);

        using CancellationTokenSource cts = new();
        IProgress<int> progress = new SyncProgress(value =>
        {
            if (value == TournamentFileService.ProgressAtQuarter) cts.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.LoadTournamentAsync(_filePath, progress, cts.Token));
    }

    [Fact]
    public async Task AlreadyCancelled_ThrowsWithoutTouchingTheFile()
    {
        const string existing = "previous save";
        await File.WriteAllTextAsync(_filePath, existing);
        TournamentFileService service = new();
        using CancellationTokenSource cts = new();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, null, cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.LoadTournamentAsync(_filePath, null, cts.Token));

        Assert.Equal(existing, await File.ReadAllTextAsync(_filePath));
    }

    [Fact]
    public async Task Load_MissingFile_Throws()
    {
        TournamentFileService service = new();

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => service.LoadTournamentAsync(Path.Combine(_directory, "missing.json"), null, CancellationToken.None));
    }

    [Fact]
    public async Task Save_TimesOut_ThrowsWithoutExternalCancellationAndKeepsExistingFile()
    {
        const string existing = "previous save";
        await File.WriteAllTextAsync(_filePath, existing);
        TournamentFileService service = new(
            async (_, _, token) => await Task.Delay(Timeout.Infinite, token),
            TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.SaveTournamentAsync(new Tournament(3), _filePath, null, CancellationToken.None));

        Assert.Equal(existing, await File.ReadAllTextAsync(_filePath));
        Assert.Equal([_filePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public void Constructor_RejectsNonPositiveTimeout()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TournamentFileService(timeout: TimeSpan.Zero));
    }

    [Fact]
    public async Task Save_DeletesStaleTempFilesButKeepsRecentOnes()
    {
        string stale = Path.Combine(_directory, ".tournament.json." + Guid.NewGuid().ToString("N") + ".tmp");
        string recent = Path.Combine(_directory, ".tournament.json." + Guid.NewGuid().ToString("N") + ".tmp");
        string unrelated = Path.Combine(_directory, ".other.json." + Guid.NewGuid().ToString("N") + ".tmp");
        string notOurs = Path.Combine(_directory, ".tournament.json.backup.tmp");
        foreach (string file in new[] { stale, recent, unrelated, notOurs })
        {
            await File.WriteAllTextAsync(file, "leftover");
        }

        DateTime old = DateTime.UtcNow - TournamentFileService.StaleTempFileTimeout - TimeSpan.FromMinutes(1);
        File.SetLastWriteTimeUtc(stale, old);
        File.SetLastWriteTimeUtc(unrelated, old);
        File.SetLastWriteTimeUtc(notOurs, old);

        await new TournamentFileService().SaveTournamentAsync(new Tournament(3), _filePath, null, CancellationToken.None);

        Assert.False(File.Exists(stale));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(unrelated));
        Assert.True(File.Exists(notOurs));
    }

    [Fact]
    public async Task Save_TargetLostDuringFailedReplace_KeepsTempFileAsOnlyCopy()
    {
        await File.WriteAllTextAsync(_filePath, "previous save");
        string? tempPath = null;

        // Simulates the state ReplaceFile leaves behind when it removed the target but could not
        // rename the replacement: the target is gone and only the temporary file has the data.
        TournamentFileService service = new(
            async (path, content, _) =>
            {
                tempPath = path;
                await File.WriteAllBytesAsync(path, content, _);
                File.Delete(_filePath);
                throw new IOException("Unable to move replacement");
            });

        IOException error = await Assert.ThrowsAsync<IOException>(
            () => service.SaveTournamentAsync(new Tournament(3) { Name = "New" }, _filePath, null, CancellationToken.None));

        Assert.NotNull(tempPath);
        Assert.True(File.Exists(tempPath));
        Assert.Contains(tempPath, error.Message);
        Assert.Contains("\"New\"", await File.ReadAllTextAsync(tempPath));
    }

    [Fact]
    public async Task Save_OverExistingFile_KeepsCreationTime()
    {
        await File.WriteAllTextAsync(_filePath, "previous save");
        DateTime created = new(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        File.SetCreationTimeUtc(_filePath, created);

        await new TournamentFileService().SaveTournamentAsync(new Tournament(3), _filePath, null, CancellationToken.None);

        Assert.Equal(created, File.GetCreationTimeUtc(_filePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EmptyPath_IsRejected(string path)
    {
        TournamentFileService service = new();

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.SaveTournamentAsync(new Tournament(3), path, null, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.LoadTournamentAsync(path, null, CancellationToken.None));
    }

    // Progress<T> posts to the synchronization context; this reports synchronously so the
    // test can cancel at an exact point in the operation.
    private sealed class SyncProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
