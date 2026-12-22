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

using GoCarlos.NET.Services.Impl;

namespace GoCarlos.NET.Tests.Services;

public sealed class TournamentExportServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "GoCarlosExportTests_" + Guid.NewGuid());

    public TournamentExportServiceTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void TryWriteExport_Success_WritesFileAndReportsNoError()
    {
        string path = Path.Combine(_directory, "export.txt");
        string? error = null;

        bool written = TournamentExportService.TryWriteExport(
            () => File.Create(path), writer => writer.Write("wallist"), message => error = message);

        Assert.True(written);
        Assert.Null(error);
        Assert.Equal("wallist", File.ReadAllText(path));
    }

    [Fact]
    public void TryWriteExport_FileLockedByAnotherProgram_ShowsErrorInsteadOfThrowing()
    {
        string path = Path.Combine(_directory, "locked.txt");
        using FileStream lockHandle = new(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        string? error = null;

        bool written = TournamentExportService.TryWriteExport(
            () => File.Create(path), writer => writer.Write("x"), message => error = message);

        Assert.False(written);
        Assert.NotNull(error);
        Assert.StartsWith("Nepodarilo sa exportovať do súboru!", error);
    }

    [Fact]
    public void TryWriteExport_AccessDeniedWhileWriting_ShowsError()
    {
        string? error = null;

        bool written = TournamentExportService.TryWriteExport(
            () => new MemoryStream(),
            _ => throw new UnauthorizedAccessException("Access denied."),
            message => error = message);

        Assert.False(written);
        Assert.Contains("Access denied.", error);
    }

    [Fact]
    public void TryWriteExport_ProgrammingError_IsNotSwallowed()
    {
        string? error = null;

        Assert.Throws<InvalidOperationException>(() => TournamentExportService.TryWriteExport(
            () => new MemoryStream(),
            _ => throw new InvalidOperationException("bug"),
            message => error = message));
        Assert.Null(error);
    }

    [Fact]
    public void TryWriteExport_PathSuccess_ReplacesExistingFile()
    {
        string path = Path.Combine(_directory, "replace.txt");
        File.WriteAllText(path, "old content");
        string? error = null;

        bool written = TournamentExportService.TryWriteExport(
            path,
            writer => writer.Write("new content"),
            message => error = message);

        Assert.True(written);
        Assert.Null(error);
        Assert.Equal("new content", File.ReadAllText(path));
    }

    [Fact]
    public void TryWriteExport_WriteFailure_PreservesExistingFile()
    {
        string path = Path.Combine(_directory, "preserved.txt");
        File.WriteAllText(path, "old content");
        string? error = null;

        bool written = TournamentExportService.TryWriteExport(
            path,
            writer =>
            {
                writer.Write("partial");
                throw new IOException("Disk full.");
            },
            message => error = message);

        Assert.False(written);
        Assert.Contains("Disk full.", error);
        Assert.Equal("old content", File.ReadAllText(path));
        Assert.Empty(Directory.EnumerateFiles(_directory, ".*"));
    }
}
