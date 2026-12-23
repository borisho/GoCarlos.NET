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
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.Tests.Services;
using GoCarlos.NET.ViewModels;
using GoCarlos.NET.ViewModels.Records;
using Newtonsoft.Json;

namespace GoCarlos.NET.Tests.ViewModels;

public class PersistenceViewModelTests
{

    private TournamentState _state = new(new Tournament(5));

    private PersistenceViewModel CreatePersistence(
        ITournamentFileService fileService,
        Action<string>? showPersistenceError = null,
        Func<string, string, bool>? confirm = null,
        IFileDialogService? fileDialogs = null)
    {
        _state = new TournamentState(new Tournament(5));
        TestNotificationService notificationService = new()
        {
            OnError = showPersistenceError,
            OnConfirm = confirm
        };

        return new PersistenceViewModel(fileService, fileDialogs
            ?? new FakeFileDialogService(), _state, notificationService, new CriteriaCalculator());
    }

    // Save and snapshot tests

    [Fact]
    public async Task SaveTournament_WriteFailure_ShowsError()
    {
        string? error = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (_) => throw new IOException("Disk is full.")),
            message => error = message);
        _state.Tournament.Name = "Unsaved";

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("Nepodarilo sa uložiť turnaj do súboru!", error);
        Assert.Contains("Disk is full.", error);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_Cancellation_ShowsTimeoutError()
    {
        string? error = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(new OperationCanceledException())),
            message => error = message);
        _state.Tournament.Name = "Unsaved";

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("operácia trvala dlhšie ako 30 sekúnd", error);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_Saves_RecievesSnapshot()
    {
        Tournament? savedTournament = null;
        string? error = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (saved) =>
            {
                savedTournament = saved;
                return Task.CompletedTask;
            }),
            message => error = message);

        Assert.False(viewModel.HasUnsavedChanges);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.NotSame(_state.Tournament, savedTournament);
        Assert.Equal(_state.Tournament.Name, savedTournament?.Name);
        Assert.Equal(_state.Tournament.Players.Select(p => p.FullName),
            savedTournament?.Players.Select(p => p.FullName));
        Assert.Equal(_state.Tournament.Rounds.Select(r => r.Pairings.Count),
            savedTournament?.Rounds.Select(r => r.Pairings.Count));
        Assert.Equal(_state.Tournament.CurrentRound, savedTournament?.CurrentRound);
        Assert.Null(error);
        Assert.False(viewModel.HasUnsavedChanges);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_MutationAfterStartDoesNotChangeSnapshot()
    {
        Tournament? savedTournament = null;
        TaskCompletionSource saveStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (saved) =>
            {
                savedTournament = saved;
                saveStarted.SetResult();
                return saveCompletion.Task;
            }));

        Assert.False(viewModel.HasUnsavedChanges);
        _state.Tournament.Name = "Before save";
        Assert.True(viewModel.HasUnsavedChanges);
        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await saveStarted.Task;

        _state.Tournament.Name = "After save";
        _state.Tournament.Players.Add(TestExtensions.CreatePlayer("Added", "After"));

        Assert.NotNull(savedTournament);
        Assert.Equal("Before save", savedTournament.Name);
        Assert.Empty(savedTournament.Players);

        saveCompletion.SetResult();
        await save;
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task SaveTournament_JsonFailure()
    {
        string? error = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(
                new JsonSerializationException("Invalid"))), message => error = message);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Contains("Nepodarilo sa pripraviť alebo serializovať turnaj!", error);
        Assert.Contains("Invalid", error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
        Assert.Equal(string.Empty, viewModel.PersistenceStatus);
        Assert.Equal(100, viewModel.PersistenceProgress);
    }

    [Fact]
    public async Task SaveTournament_IgnoresConcurrentSaveRequests()
    {
        int saveCount = 0;
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(saveAsync: (_) =>
        {
            saveCount++;
            return saveCompletion.Task;
        }));

        Task firstSave = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task secondSave = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        saveCompletion.SetResult();
        await Task.WhenAll(firstSave, secondSave);

        Assert.Equal(1, saveCount);
    }

    [Fact]
    public async Task SaveFailure_ReleasesSemaphoreForFollowingLoad()
    {
        int loadCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return Task.FromResult<Tournament?>(null);
        },
        saveAsync: (_) => Task.FromException(new IOException("Disk is full!"))),
        _ => { });

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal(1, loadCount);
    }

    // Load tests

    [Fact]
    public async Task LoadTournament_IgnoresConcurrentLoadRequests()
    {
        int loadCount = 0;
        TaskCompletionSource<Tournament?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return completion.Task;
        }));

        Task firstLoad = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Task secondLoad = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        completion.SetResult(null);
        await Task.WhenAll(firstLoad, secondLoad);

        Assert.Equal(1, loadCount);
    }

    [Fact]
    public async Task LoadAndSave_IgnoreWhileOtherRunning()
    {
        int loadCount = 0, saveCount = 0;
        TaskCompletionSource<Tournament?> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(loadAsync: () =>
        {
            loadCount++;
            return completion.Task;
        },
        saveAsync: (_) =>
        {
            saveCount++;
            return Task.CompletedTask;
        }));

        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        completion.SetResult(null);
        await Task.WhenAll(load, save);

        Assert.Equal(1, loadCount);
        Assert.Equal(0, saveCount);
    }

    [Fact]
    public async Task LoadFailure_ReleasesSemaphoreForFollowingSave()
    {
        int saveCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(
            loadAsync: () => Task.FromException<Tournament?>(new IOException("Invalid file!")),
            saveAsync: (_) =>
            {
                saveCount++;
                return Task.CompletedTask;
            }),
            _ => { });

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Equal(1, saveCount);
    }

    [Fact]
    public async Task LoadException_DoesNotReplaceTournament()
    {
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(
            loadAsync: () => Task.FromException<Tournament?>(new IOException("Invalid file!"))),
            _ => { });
        Tournament originalTournament = _state.Tournament;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(originalTournament, _state.Tournament);
    }

    [Fact]
    public async Task LoadFinishingDuringCreateBarrier_IsDiscarded()
    {
        TaskCompletionSource<Tournament?> loadCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => loadCompletion.Task));
        Tournament original = _state.Tournament;

        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        using GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier();
        loadCompletion.SetResult(new Tournament(5));

        await load;

        Assert.Same(original, _state.Tournament);
    }

    [Fact]
    public async Task LoadTournament_CancelledAfterFileWasRead_DiscardsLoadedTournament()
    {
        PersistenceViewModel? viewModel = null;
        string? error = null;
        int events = 0;
        viewModel = CreatePersistence(
            new FakeTournamentFileService(loadWithTokenAsync: _ =>
            {
                // The file has been read completely when the user presses Cancel.
                viewModel!.CancelActivePersistenceCommand.Execute(null);
                return Task.FromResult<Tournament?>(new Tournament(5));
            }),
            message => error = message);
        Tournament original = _state.Tournament;
        original.Name = "Unsaved";
        _state.TournamentStateChanged += (_, _) => events++;

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(original, _state.Tournament);
        Assert.Equal(0, events);
        Assert.Null(error);
        Assert.True(viewModel.HasUnsavedChanges);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
    }

    [Fact]
    public async Task LoadTournament_EditDuringLoad_IsDetectedBeforeApplying()
    {
        TaskCompletionSource<Tournament?> loadCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource loadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool confirmationCalled = false;
        Tournament loaded = new(3);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadWithTokenAsync: _ =>
            {
                loadStarted.SetResult();
                return loadCompletion.Task;
            }),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return true;
            });
        Tournament original = _state.Tournament;
        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await loadStarted.Task;

        original.Name = "Edited during load";
        loadCompletion.SetResult(loaded);
        await load;

        Assert.True(confirmationCalled);
        Assert.Same(loaded, _state.Tournament);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_ReplacementDuringLoad_DiscardsLoadedResult()
    {
        TaskCompletionSource<Tournament?> loadCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource loadStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool confirmationCalled = false;
        Tournament loaded = new(3);
        Tournament replacement = new(4);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadWithTokenAsync: _ =>
            {
                loadStarted.SetResult();
                return loadCompletion.Task;
            }),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return true;
            });
        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await loadStarted.Task;

        Assert.True(_state.TrySwap(replacement));
        loadCompletion.SetResult(loaded);
        await load;

        Assert.False(confirmationCalled);
        Assert.Same(replacement, _state.Tournament);
    }

    [Fact]
    public async Task LoadTournament_EditDuringConfirmation_RequiresConfirmationAgain()
    {
        int confirmationCount = 0;
        Tournament loaded = new(3);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)),
            confirm: (_, _) =>
            {
                confirmationCount++;
                if (confirmationCount == 1)
                    _state.Tournament.Name = "Edited while confirming";
                return true;
            });
        _state.Tournament.Name = "Initial edit";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal(2, confirmationCount);
        Assert.Same(loaded, _state.Tournament);
    }

    [Fact]
    public async Task LoadTournament_ReplacementDuringConfirmation_DiscardsLoadedResult()
    {
        Tournament loaded = new(3);
        Tournament replacement = new(4);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)),
            confirm: (_, _) =>
            {
                Assert.True(_state.TrySwap(replacement));
                return true;
            });
        _state.Tournament.Name = "Unsaved";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(replacement, _state.Tournament);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_CancelledDuringConfirmation_DiscardsLoadedResult()
    {
        PersistenceViewModel? viewModel = null;
        Tournament loaded = new(3);
        viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)),
            confirm: (_, _) =>
            {
                viewModel!.CancelActivePersistenceCommand.Execute(null);
                return true;
            });
        Tournament original = _state.Tournament;
        original.Name = "Unsaved";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Same(original, _state.Tournament);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_RaisesTournamentReplacedEvent()
    {
        Tournament loaded = new(5);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)));
        List<TournamentStateChangedEventArgs> received = [];
        _state.TournamentStateChanged += (_, e) => received.Add(e);

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        TournamentStateChangedEventArgs change = Assert.Single(received);
        Assert.Equal(TournamentChangeType.TournamentReplaced, change.Changes);
        Assert.Same(loaded, change.Tournament);
        Assert.Same(loaded, _state.Tournament);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_DirtyAndRejected_PromptsAfterLoadingAndKeepsCurrentTournament()
    {
        bool loadCompleted = false;
        bool confirmationCalled = false;
        Tournament loaded = new(3);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () =>
            {
                loadCompleted = true;
                return Task.FromResult<Tournament?>(loaded);
            }),
            confirm: (message, title) =>
            {
                confirmationCalled = true;
                Assert.True(loadCompleted);
                Assert.Contains("Otvoriť turnaj", message);
                Assert.Equal("Otvoriť turnaj", title);
                return false;
            });
        Tournament original = _state.Tournament;
        original.Name = "Unsaved";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.True(confirmationCalled);
        Assert.Same(original, _state.Tournament);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_CleanSkipsConfirmation()
    {
        bool confirmationCalled = false;
        Tournament loaded = new(3);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.False(confirmationCalled);
        Assert.Same(loaded, _state.Tournament);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_DirtyAndAccepted_AppliesTournamentAndResetsBaseline()
    {
        Tournament loaded = new(3);
        string? confirmationTitle = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(loaded)),
            confirm: (_, title) =>
            {
                confirmationTitle = title;
                return true;
            });
        _state.Tournament.Name = "Unsaved";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal("Otvoriť turnaj", confirmationTitle);
        Assert.Same(loaded, _state.Tournament);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadTournament_Failure_DoesNotPromptForUnsavedChanges()
    {
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromException<Tournament?>(new IOException("Bad file"))),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return true;
            });
        _state.Tournament.Name = "Unsaved";

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.False(confirmationCalled);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task CreateNewTournament_Success_ResetsCleanBaseline()
    {
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService());
        Tournament original = _state.Tournament;
        _state.Tournament.Name = "Unsaved";
        Assert.True(viewModel.HasUnsavedChanges);

        await viewModel.CreateNewTournamentCommand.ExecuteAsync(null);

        Assert.NotSame(original, _state.Tournament);
        Assert.Equal(5, _state.Tournament.NumberOfRounds);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task CreateNewTournament_CleanSkipsConfirmation()
    {
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });
        Tournament original = _state.Tournament;

        await viewModel.CreateNewTournamentCommand.ExecuteAsync(null);

        Assert.False(confirmationCalled);
        Assert.NotSame(original, _state.Tournament);
        Assert.False(viewModel.HasUnsavedChanges);
    }

    [Theory]
    [InlineData("Exit")]
    [InlineData("New")]
    [InlineData("Open")]
    public async Task DestructiveAction_RevertedEditsAndNavigationSkipConfirmation(string action)
    {
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () => Task.FromResult<Tournament?>(new Tournament(3))),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });
        Tournament tournament = _state.Tournament;
        string originalName = tournament.Name;
        tournament.Name = "Temporary edit";
        tournament.Name = originalName;
        tournament.CurrentRound = 2;

        Assert.False(viewModel.HasUnsavedChanges);

        switch (action)
        {
            case "Exit":
                Assert.True(await viewModel.RequestCloseAsync());
                break;
            case "New":
                await viewModel.CreateNewTournamentCommand.ExecuteAsync(null);
                break;
            case "Open":
                await viewModel.LoadTournamentCommand.ExecuteAsync(null);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }

        Assert.False(confirmationCalled);
    }

    [Fact]
    public async Task CreateNewTournament_DirtyWaitsForSaveBeforeConfirmation()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: _ =>
            {
                _state.Tournament.Name = "Edited during save";
                return saveCompletion.Task;
            }),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });
        Tournament original = _state.Tournament;
        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task create = viewModel.CreateNewTournamentCommand.ExecuteAsync(null);

        Assert.False(confirmationCalled);
        saveCompletion.SetResult();
        await Task.WhenAll(save, create);

        Assert.True(confirmationCalled);
        Assert.Same(original, _state.Tournament);
        Assert.True(viewModel.HasUnsavedChanges);
    }

    [Fact]
    public async Task LoadAndSave_UseThePathChosenInTheFileDialog()
    {
        FakeTournamentFileService files = new(loadAsync: () => Task.FromResult<Tournament?>(new Tournament(3)));
        FakeFileDialogService fileDialogs = new(@"C:\turnaje\cup.json");
        PersistenceViewModel viewModel = CreatePersistence(files, fileDialogs: fileDialogs);

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal([@"C:\turnaje\cup.json"], files.SavedPaths);
        Assert.Equal([@"C:\turnaje\cup.json"], files.LoadedPaths);
        Assert.Equal(1, fileDialogs.SaveCount);
        Assert.Equal(1, fileDialogs.OpenCount);
        Assert.Equal(3, _state.Tournament.NumberOfRounds);
    }

    // Persistence barriers

    [Fact]
    public async Task BarrierActivePersistence_WaitsUntilLoadCompletes()
    {
        TaskCompletionSource<Tournament?> loadCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(loadAsync: () => loadCompletion.Task));

        Task load = viewModel.LoadTournamentCommand.ExecuteAsync(null);
        using GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier();

        Assert.False(barrier.ActivePersistence.IsCompleted);
        loadCompletion.SetResult(null);
        await Task.WhenAll(load, barrier.ActivePersistence);
    }

    [Fact]
    public async Task BarrierActivePersistence_WaitsUntilSaveCompletes()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService(saveAsync: (_) => saveCompletion.Task));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        using GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier();

        Assert.False(barrier.ActivePersistence.IsCompleted);
        saveCompletion.SetResult();
        await Task.WhenAll(save, barrier.ActivePersistence);
    }

    [Fact]
    public void BarrierActivePersistence_WhenIdle_IsCompleted()
    {
        PersistenceViewModel viewModel = CreatePersistence(new FakeTournamentFileService());

        using GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier();

        Assert.True(barrier.ActivePersistence.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task PersistenceBarrier_BlocksAndReleasesConcurrentOperations()
    {
        int loadCount = 0;
        int saveCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(
                loadAsync: () =>
                {
                    loadCount++;
                    return Task.FromResult<Tournament?>(null);
                },
                saveAsync: _ =>
                {
                    saveCount++;
                    return Task.CompletedTask;
                }));

        using (GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier())
        {
            await barrier.ActivePersistence;
            await viewModel.LoadTournamentCommand.ExecuteAsync(null);
            await viewModel.SaveTournamentCommand.ExecuteAsync(null);

            Assert.Equal(0, loadCount);
            Assert.Equal(0, saveCount);
        }

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);

        Assert.Equal(1, loadCount);
        Assert.Equal(1, saveCount);
    }

    // Close requests and close state

    [Fact]
    public async Task RequestCloseAsync_UsesInjectedDialogService()
    {
        string? receivedMessage = null;
        string? receivedTitle = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(),
            confirm: (message, title) =>
            {
                receivedMessage = message;
                receivedTitle = title;
                return false;
            });
        _state.Tournament.Name = "Unsaved";

        Assert.False(await viewModel.RequestCloseAsync());
        Assert.Contains("Ukončiť program", receivedMessage);
        Assert.Equal("Ukončiť program", receivedTitle);
    }

    [Fact]
    public async Task RequestCloseAsync_CleanTournamentSkipsConfirmation()
    {
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });

        Assert.True(await viewModel.RequestCloseAsync());
        Assert.False(confirmationCalled);
    }

    [Fact]
    public async Task RequestCloseAsync_WaitsForActivePersistenceBeforeConfirmation()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (_) =>
            {
                _state.Tournament.Name = "Edited while save is pending";
                return saveCompletion.Task;
            }),
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return true;
            });

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task<bool> closeCheck = viewModel.RequestCloseAsync();

        Assert.False(closeCheck.IsCompleted);
        Assert.False(confirmationCalled);

        saveCompletion.SetResult();
        await Task.WhenAll(save, closeCheck);

        Assert.True(await closeCheck);
        Assert.True(confirmationCalled);
    }

    [Fact]
    public async Task RequestCloseAsync_PersistenceFailureStillAllowsConfirmationAndReset()
    {
        bool confirmationCalled = false;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: (_) => Task.FromException(new IOException("Disk is full"))),
            message => { },
            confirm: (_, _) =>
            {
                confirmationCalled = true;
                return false;
            });
        _state.Tournament.Name = "Unsaved";

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.False(await viewModel.RequestCloseAsync());
        Assert.True(confirmationCalled);
    }

    [Fact]
    public async Task ApprovedClose_CommitsPersistenceBarrier()
    {
        int loadCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () =>
            {
                loadCount++;
                return Task.FromResult<Tournament?>(null);
            }),
            confirm: (_, _) => true);

        Assert.True(await viewModel.RequestCloseAsync());
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Equal(0, loadCount);
    }

    [Fact]
    public async Task ApprovedCloseThenCreateScope_BlocksUntilResetThenOperationsResume()
    {
        int loadCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () =>
            {
                loadCount++;
                return Task.FromResult<Tournament?>(null);
            }),
            confirm: (_, _) => true);

        Assert.True(await viewModel.RequestCloseAsync());

        using (GoCarlosBarrier createScope = viewModel.Coordinator.AcquireBarrier())
        {
            await createScope.ActivePersistence;
        }

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Assert.Equal(0, loadCount);

        viewModel.Coordinator.ResetClose();
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Assert.Equal(1, loadCount);
    }

    [Fact]
    public async Task FailedClose_ResetClose_AllowsSaveAndLoadAgain()
    {
        int loadCount = 0;
        int saveCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(
                loadAsync: () =>
                {
                    loadCount++;
                    return Task.FromResult<Tournament?>(null);
                },
                saveAsync: _ =>
                {
                    saveCount++;
                    return Task.CompletedTask;
                }),
            confirm: (_, _) => true);

        Assert.True(await viewModel.RequestCloseAsync());

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.Equal(0, loadCount);
        Assert.Equal(0, saveCount);

        // Simulates the MainWindow.OnClosing catch after Close() failed.
        viewModel.Coordinator.ResetClose();

        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.Equal(1, loadCount);
        Assert.Equal(1, saveCount);
    }

    [Fact]
    public async Task IsCloseApprovedAndInProcess_ReflectCloseRequest()
    {
        TaskCompletionSource saveCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveAsync: _ => saveCompletion.Task),
            confirm: (_, _) => true);

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Task<bool> close = viewModel.RequestCloseAsync();

        Assert.True(viewModel.Coordinator.CloseInProcess);
        Assert.False(viewModel.Coordinator.CloseApproved);

        saveCompletion.SetResult();
        Assert.True(await close);
        await save;

        Assert.False(viewModel.Coordinator.CloseInProcess);
        Assert.True(viewModel.Coordinator.CloseApproved);

        viewModel.Coordinator.ResetClose();
        Assert.False(viewModel.Coordinator.CloseApproved);
    }

    // Cancellation and reset tests

    [Fact]
    public async Task ResetClose_DoesNotCancelActiveSave()
    {
        CancellationToken observedToken = default;
        TaskCompletionSource releaseSave = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveWithTokenAsync: (_, token) =>
            {
                observedToken = token;
                return releaseSave.Task;
            }));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        viewModel.Coordinator.ResetClose();

        Assert.False(observedToken.IsCancellationRequested);

        releaseSave.SetResult();
        await save;
    }

    [Fact]
    public async Task CancelActivePersistence_CancelsActiveSave()
    {
        CancellationToken observedToken = default;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveWithTokenAsync: (_, token) =>
            {
                observedToken = token;
                return Task.Delay(Timeout.Infinite, token);
            }));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsPersistenceOperationInProgress);

        viewModel.CancelActivePersistence();
        await save;

        Assert.True(observedToken.IsCancellationRequested);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
    }

    [Fact]
    public async Task ExternalCancellation_DoesNotShowTimeoutError()
    {
        string? error = null;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveWithTokenAsync: (_, token) => Task.Delay(Timeout.Infinite, token)),
            message => error = message);

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        viewModel.CancelActivePersistence();

        await save;
        Assert.Null(error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
    }

    [Fact]
    public async Task AwaitingActivePersistence_WhenCancelled_CompletesOnlyAfterWorkEnds()
    {
        TaskCompletionSource cancellationObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseWork = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveWithTokenAsync: async (_, token) =>
            {
                using CancellationTokenRegistration registration =
                    token.Register(() => cancellationObserved.TrySetResult());

                // Simulates a write that needs time to stop after cancellation.
                await releaseWork.Task;
                token.ThrowIfCancellationRequested();
            }));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        using GoCarlosBarrier barrier = viewModel.Coordinator.AcquireBarrier();

        viewModel.CancelActivePersistence();
        await cancellationObserved.Task;

        Assert.False(barrier.ActivePersistence.IsCompleted);
        Assert.True(viewModel.IsPersistenceOperationInProgress);

        releaseWork.SetResult();
        await barrier.ActivePersistence;
        await save;

        Assert.True(barrier.ActivePersistence.IsCompletedSuccessfully);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
    }

    [Fact]
    public async Task ResetClose_PreservesBarriersAndOperationsRemainBlocked()
    {
        int loadCount = 0;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(loadAsync: () =>
            {
                loadCount++;
                return Task.FromResult<Tournament?>(null);
            }));

        GoCarlosBarrier first = viewModel.Coordinator.AcquireBarrier();
        GoCarlosBarrier second = viewModel.Coordinator.AcquireBarrier();

        viewModel.Coordinator.ResetClose();
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Assert.Equal(0, loadCount);

        first.Dispose();
        second.Dispose();
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);
        Assert.Equal(1, loadCount);
    }

    [Fact]
    public async Task CancelActivePersistenceCommand_IsEnabledOnlyWhileOperationRuns()
    {
        CancellationToken observedToken = default;
        PersistenceViewModel viewModel = CreatePersistence(
            new FakeTournamentFileService(saveWithTokenAsync: (_, token) =>
            {
                observedToken = token;
                return Task.Delay(Timeout.Infinite, token);
            }));

        Assert.False(viewModel.CancelActivePersistenceCommand.CanExecute(null));

        Task save = viewModel.SaveTournamentCommand.ExecuteAsync(null);
        Assert.True(viewModel.CancelActivePersistenceCommand.CanExecute(null));

        viewModel.CancelActivePersistenceCommand.Execute(null);
        await save;

        Assert.True(observedToken.IsCancellationRequested);
        Assert.False(viewModel.CancelActivePersistenceCommand.CanExecute(null));
    }

    // File dialog tests

    [Fact]
    public async Task FileDialogCancelled_DoesNotTouchFilesOrTournament()
    {
        string? error = null;
        FakeTournamentFileService files = new();
        PersistenceViewModel viewModel = CreatePersistence(files, message => error = message,
            fileDialogs: new FakeFileDialogService(path: null));
        Tournament original = _state.Tournament;

        await viewModel.SaveTournamentCommand.ExecuteAsync(null);
        await viewModel.LoadTournamentCommand.ExecuteAsync(null);

        Assert.Empty(files.SavedPaths);
        Assert.Empty(files.LoadedPaths);
        Assert.Same(original, _state.Tournament);
        Assert.Null(error);
        Assert.False(viewModel.IsPersistenceOperationInProgress);
    }

    // Constructor validation

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        FakeTournamentFileService files = new();
        FakeFileDialogService fileDialogs = new();
        TournamentState state = new(new Tournament(5));
        TestNotificationService notifications = new();

        CriteriaCalculator calculator = new();
        Assert.Throws<ArgumentNullException>(() => new PersistenceViewModel(null!, fileDialogs, state, notifications, calculator));
        Assert.Throws<ArgumentNullException>(() => new PersistenceViewModel(files, null!, state, notifications, calculator));
        Assert.Throws<ArgumentNullException>(() => new PersistenceViewModel(files, fileDialogs, null!, notifications, calculator));
        Assert.Throws<ArgumentNullException>(() => new PersistenceViewModel(files, fileDialogs, state, null!, calculator));
        Assert.Throws<ArgumentNullException>(() => new PersistenceViewModel(files, fileDialogs, state, notifications, null!));
    }
}
