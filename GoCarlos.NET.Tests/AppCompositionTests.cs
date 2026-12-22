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
using GoCarlos.NET.Services.Impl;
using GoCarlos.NET.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GoCarlos.NET.Tests;

public class AppCompositionTests
{
    [Fact]
    public void Host_ValidatesRegistrationsAndResolvesSharedSingletons()
    {
        using IHost host = App.CreateHostBuilder().Build();
        IServiceProvider services = host.Services;

        MainViewModel mainViewModel = services.GetRequiredService<MainViewModel>();
        PersistenceViewModel persistenceViewModel = services.GetRequiredService<PersistenceViewModel>();
        ITournamentState tournamentState = services.GetRequiredService<ITournamentState>();
        IPairingService pairingService = services.GetRequiredService<IPairingService>();

        Assert.Same(mainViewModel, services.GetRequiredService<MainViewModel>());
        Assert.Same(persistenceViewModel, mainViewModel.Persistence);
        Assert.Same(tournamentState, mainViewModel.TournamentState);
        Assert.Same(tournamentState, persistenceViewModel.TournamentState);
        Assert.Same(tournamentState.Tournament, mainViewModel.Tournament);
        Assert.Equal(1m, tournamentState.Tournament.TopGroupBar);

        Player player = new(new EGD_Data
        {
            Name = "Test",
            Last_Name = "Player",
            Grade = "1d",
            Gor = "2100",
        }, 5);
        mainViewModel.PlayerList.AddPlayer(player);
        PlayerViewModel playerViewModel = Assert.Single(mainViewModel.PlayerList.Players);
        Assert.Same(tournamentState, playerViewModel.TournamentState);
        Assert.Same(tournamentState.Tournament, persistenceViewModel.TournamentState.Tournament);

        Assert.IsType<PairingService>(pairingService);
        Assert.Same(pairingService, services.GetRequiredService<IPairingService>());
    }
}
