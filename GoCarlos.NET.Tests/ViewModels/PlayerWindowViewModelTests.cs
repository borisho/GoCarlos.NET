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
using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Services.Api;
using GoCarlos.NET.ViewModels;
using Newtonsoft.Json;

namespace GoCarlos.NET.Tests.ViewModels;

public class PlayerWindowViewModelTests
{
    // Add and edit behavior

    [Fact]
    public void AddPlayer_ValidData_RaisesEventAndRequestsClose()
    {
        FakeEgdService egd = new();
        FakeNotificationService notifications = new();
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            notifications,
            new TestEgdSelectionDialogService(),
            egd)
        {
            Data = new EgdDataViewModel
            {
                Name = "Test",
                Last_Name = "Player",
            },
        };

        Player? result = null;
        int closeRequests = 0;
        viewModel.TryAddPlayer = player =>
        {
            result = player;
            return true;
        };
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.AddPlayerCommand.Execute(null);

        Assert.NotNull(result);
        Assert.Equal("Test", result.Data.Name);
        Assert.Equal("Player", result.Data.Last_Name);
        Assert.Equal(1, closeRequests);

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void AddPlayer_InvalidData_ReportsWarningAndDoesNotClose()
    {
        FakeEgdService egd = new();
        FakeNotificationService notifications = new();
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            notifications,
            new TestEgdSelectionDialogService(),
            egd);

        int closeRequests = 0;
        viewModel.CloseRequested += OnCloseRequested;

        viewModel.AddPlayerCommand.Execute(null);

        Assert.Single(notifications.Warnings);
        Assert.Equal(0, closeRequests);
        Assert.False(viewModel.AddPlayerCommand.CanExecute(null));

        viewModel.CloseRequested -= OnCloseRequested;

        void OnCloseRequested(object? sender, EventArgs e) => closeRequests++;
    }

    [Fact]
    public void AddPlayer_AddOneMore_DoesNotCloseAndResetForm()
    {
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            true,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService())
        {
            Data = new EgdDataViewModel
            {
                Name = "First",
                Last_Name = "Player",
                Gor = "2100",
            },
        };

        int closeRequests = 0;
        int addedPlayers = 0;
        viewModel.TryAddPlayer = _ =>
        {
            addedPlayers++;
            return true;
        };
        viewModel.CloseRequested += (_, _) => closeRequests++;

        viewModel.AddPlayerCommand.Execute(null);

        Assert.Equal(1, addedPlayers);
        Assert.Equal(0, closeRequests);
        Assert.Equal(string.Empty, viewModel.Data.Name);
        Assert.Equal(string.Empty, viewModel.Data.Last_Name);
        Assert.Equal(string.Empty, viewModel.Data.Gor);
        Assert.All(viewModel.RoundSelections, selection => Assert.True(selection.IsSelected));
    }

    [Fact]
    public void EditPlayerCommand_IsEnabledOnlyForExistingPlayer()
    {
        PlayerWindowViewModel addViewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        Assert.False(addViewModel.EditPlayerCommand.CanExecute(null));

        Player existing = new(new EGD_Data(), 5);
        PlayerViewModel existingViewModel = new(new Tournament(5), existing);
        PlayerWindowViewModel editViewModel = new(
            existingViewModel,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        Assert.True(editViewModel.EditPlayerCommand.CanExecute(null));
    }

    [Fact]
    public void SetPlayingRounds_RemovesRoundsOutsideCurrentCount()
    {
        Player existing = new(new EGD_Data(), 5);
        PlayerViewModel existingViewModel = new(new Tournament(5), existing);
        PlayerWindowViewModel viewModel = new(
            existingViewModel,
            3,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        viewModel.RoundSelections[0].IsSelected = false;
        viewModel.RoundSelections[1].IsSelected = true;

        viewModel.TryEditPlayer = editedPlayer =>
        {
            existing.RoundsPlaying.Clear();
            foreach (sbyte round in editedPlayer.RoundsPlaying)
                existing.RoundsPlaying.Add(round);

            return true;
        };

        viewModel.EditPlayerCommand.Execute(null);

        Assert.DoesNotContain((sbyte)0, existing.RoundsPlaying);
        Assert.Contains((sbyte)1, existing.RoundsPlaying);
        Assert.DoesNotContain((sbyte)3, existing.RoundsPlaying);
        Assert.DoesNotContain((sbyte)4, existing.RoundsPlaying);
    }

    [Fact]
    public void EditPlayer_CreatesFreshEGDDataAndDoesNotReuseEditorInstance()
    {
        EGD_Data originalData = new()
        {
            Name = "Original",
            Last_Name = "Player",
            Gor = "2500",
        };
        Player existing = new(originalData, 5);
        PlayerWindowViewModel viewModel = new(
            new PlayerViewModel(new Tournament(5), existing),
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        viewModel.Data.Name = "Edited";
        EGD_Data? committedData = null;
        viewModel.TryEditPlayer = player =>
        {
            committedData = player.Data;
            return true;
        };

        viewModel.EditPlayerCommand.Execute(null);

        Assert.NotNull(committedData);
        Assert.Equal("Edited", committedData.Name);
        Assert.NotSame(originalData, committedData);
    }

    // Constructor and round state

    [Fact]
    public void Constructor_CreatesRoundSelectionsForTournamentRounds()
    {
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        Assert.Equal(5, viewModel.RoundSelections.Count);
        Assert.Equal(new sbyte[] { 0, 1, 2, 3, 4 }, viewModel.RoundSelections.Select(r => r.RoundNumber));
    }

    [Fact]
    public void NumberOfRoundsChange_RebuildsRoundSelections()
    {
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService())
        {
            NumberOfRounds = 3,
        };

        Assert.Equal(3, viewModel.RoundSelections.Count);
    }

    [Fact]
    public void Constructor_WithNullEGDSelectionDialog_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new PlayerWindowViewModel(
            null,
            5,
            false,
            new FakeNotificationService(),
            null!,
            new FakeEgdService()));
    }

    [Fact]
    public void Constructor_CopiesExistingPlayerDataWithoutMutatingOriginal()
    {
        EGD_Data originalData = new()
        {
            Name = "Original",
            Last_Name = "Player",
            Gor = "2500",
        };
        Player existing = new(originalData, 5);
        PlayerWindowViewModel viewModel = new(
            new PlayerViewModel(new Tournament(5), existing),
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        viewModel.Data.Name = "Edited";

        Assert.Equal("Original", existing.Data.Name);
        Assert.Equal("Edited", viewModel.Data.Name);
    }

    // EGD search and cancellation

    [Fact]
    public async Task SearchByPinAsync_ValidPin_LoadsPlayer()
    {
        FakeEgdService egd = new()
        {
            PinJson = "{\"Retcode\":\"Ok\",\"Name\":\"Found\",\"Last_Name\":\"Player\"}",
        };
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            egd);
        viewModel.Data.Pin_Player = "12345";

        await viewModel.SearchByPinCommand.ExecuteAsync(null);

        Assert.Equal("Found", viewModel.Data.Name);
        Assert.Equal("Player", viewModel.Data.Last_Name);
        Assert.False(viewModel.IsBusy);
    }

    [Fact]
    public void SearchByPinAsync_EmptyPin_IsDisabled()
    {
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());

        Assert.False(viewModel.SearchByPinCommand.CanExecute(null));
    }

    [Fact]
    public void SearchByDataAsync_WhitespaceName_IsEnabled()
    {
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            new FakeEgdService());
        viewModel.Data.Last_Name = "Player";
        viewModel.Data.Name = "  ";

        Assert.True(viewModel.SearchByDataCommand.CanExecute(null));
    }

    [Fact]
    public async Task SearchByPinAsync_Deactivation_CancelsRequest()
    {
        FakeEgdService egd = new()
        {
            PinSearchCompletion = new TaskCompletionSource<EGD_Data?>(
                TaskCreationOptions.RunContinuationsAsynchronously),
        };
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            false,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            egd);
        viewModel.Data.Pin_Player = "12345";

        Task search = viewModel.SearchByPinCommand.ExecuteAsync(null);
        viewModel.IsActive = true;
        viewModel.IsActive = false;

        Assert.NotNull(egd.PinCancellationToken);
        Assert.True(egd.PinCancellationToken.Value.IsCancellationRequested);

        egd.PinSearchCompletion.SetResult(null);
        await search;
    }

    [Fact]
    public async Task AddPlayer_AddOneMore_CancelsLateEgdResponse()
    {
        FakeEgdService egd = new()
        {
            PinSearchCompletion = new TaskCompletionSource<EGD_Data?>(
                TaskCreationOptions.RunContinuationsAsynchronously),
        };
        PlayerWindowViewModel viewModel = new(
            null,
            5,
            true,
            new FakeNotificationService(),
            new TestEgdSelectionDialogService(),
            egd)
        {
            Data = new EgdDataViewModel
            {
                Name = "First",
                Last_Name = "Player",
                Pin_Player = "12345",
            },
            TryAddPlayer = _ => true
        };

        Task search = viewModel.SearchByPinCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsBusy);
        Assert.True(egd.PinCancellationToken.HasValue);

        viewModel.AddPlayerCommand.Execute(null);

        Assert.NotNull(egd.PinCancellationToken);
        Assert.True(egd.PinCancellationToken.Value.IsCancellationRequested);
        Assert.Equal(string.Empty, viewModel.Data.Name);

        egd.PinSearchCompletion.SetResult(new EGD_Data
        {
            Retcode = "Ok",
            Name = "Late",
            Last_Name = "Response",
            Gor = "2100",
        });
        await search;

        Assert.Equal(string.Empty, viewModel.Data.Name);
        Assert.Equal(string.Empty, viewModel.Data.Last_Name);
        Assert.False(viewModel.IsBusy);
    }

    // Fakes

    private sealed class FakeEgdService : IEgdService
    {
        public string PinJson { get; set; } = "{\"Retcode\":\"Ok\"}";
        public TaskCompletionSource<EGD_Data?>? PinSearchCompletion { get; set; }
        public CancellationToken? PinCancellationToken { get; private set; }

        public Task<EGD_Data?> SearchByPinAsync(string pin, CancellationToken token)
        {
            PinCancellationToken = token;
            return PinSearchCompletion?.Task
                ?? Task.FromResult(JsonConvert.DeserializeObject<EGD_Data>(PinJson));
        }

        public Task<EGD_DataList?> SearchByDataAsync(
            string lastName,
            string name,
            CancellationToken token)
            => Task.FromResult<EGD_DataList?>(
                new EGD_DataList { Retcode = "Ok", Players = [] });
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<string> Errors { get; } = [];
        public List<string> Warnings { get; } = [];

        public void ShowError(string message, string title = "Chyba") => Errors.Add(message);

        public void ShowWarning(string message, string title = "Upozornenie") => Warnings.Add(message);

        public void ShowMessage(string message, string title) { }

        public bool Confirm(string message, string title) => true;
    }
}
