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

namespace GoCarlos.NET.Tests;

public class ClosingHelperTests
{
    [Fact]
    public async Task CancelledCloseResetsState()
    {
        ClosingHelper coordinator = new();

        bool approved = await coordinator.RequestCloseAsync(() => Task.FromResult(false));

        Assert.False(approved);
        Assert.False(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
    }

    [Fact]
    public async Task ApprovedCloseSetsApprovedStateWithoutSecondConfirmation()
    {
        ClosingHelper coordinator = new();
        int confirmationCount = 0;

        bool first = await coordinator.RequestCloseAsync(() =>
        {
            confirmationCount++;
            return Task.FromResult(true);
        });
        bool second = await coordinator.RequestCloseAsync(() =>
        {
            confirmationCount++;
            return Task.FromResult(true);
        });

        Assert.True(first);
        Assert.True(second);
        Assert.True(coordinator.CloseApproved);
        Assert.Equal(1, confirmationCount);
    }

    [Fact]
    public async Task DuplicateCloseWhileInProcessDoesNotStartAnotherRequest()
    {
        ClosingHelper coordinator = new();
        TaskCompletionSource closeResponse = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int confirmationCount = 0;

        Task<bool> first = coordinator.RequestCloseAsync(async () =>
        {
            confirmationCount++;
            await closeResponse.Task;
            return true;
        });

        Task<bool> duplicate = coordinator.RequestCloseAsync(() =>
        {
            confirmationCount++;
            return Task.FromResult(true);
        });

        Assert.True(coordinator.CloseInProcess);
        Assert.False(await duplicate);
        Assert.Equal(1, confirmationCount);

        closeResponse.SetResult();
        Assert.True(await first);
        Assert.True(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
    }

    [Fact]
    public async Task FailedCloseCheckResetsState()
    {
        ClosingHelper coordinator = new();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.RequestCloseAsync(() => Task.FromException<bool>(
                new InvalidOperationException("Close check failed"))));

        Assert.False(coordinator.CloseApproved);
        Assert.False(coordinator.CloseInProcess);
    }

    [Fact]
    public async Task IdleCloseCompletesImmediatelyAndRequiresOneConfirmation()
    {
        ClosingHelper coordinator = new();
        int confirmationCount = 0;

        Task<bool> closeRequest = coordinator.RequestCloseAsync(() =>
        {
            confirmationCount++;
            return Task.FromResult(true);
        });

        Assert.True(await closeRequest);
        Assert.Equal(1, confirmationCount);
    }
}
