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

using GoCarlos.NET.Models.Egd;
using GoCarlos.NET.Services.Api;
using Newtonsoft.Json;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Services.Impl;

/// <summary>
/// Provides HTTP access to the European Go Database (EGD) for player searches.
/// </summary>
/// <remarks>
/// The service keeps an <see cref="HttpClient"/> with a socket handler whose pooled connections
/// expire after 90 seconds.
/// </remarks>
public sealed class EgdService : IEgdService
{
    private const string PlayerByPinUrl =
        "https://www.europeangodatabase.eu/EGD/GetPlayerDataByPIN.php?pin=";

    private const string PlayerByDataUrl =
        "https://www.europeangodatabase.eu/EGD/GetPlayerDataByData.php?";

    private readonly HttpClient _client;

    /// <summary>
    /// Initializes a new EGD service and configures its HTTP connection pool.
    /// </summary>
    public EgdService()
    {
        SocketsHttpHandler socketsHandler = new()
        {
            PooledConnectionLifetime = TimeSpan.FromSeconds(90)
        };

        _client = new HttpClient(socketsHandler);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// EscapeDataString URL-encodes the PIN before querying the EGD player-by-PIN endpoint.
    /// </remarks>
    public async Task<EGD_Data?> SearchByPinAsync(string pin, CancellationToken token)
    {
        string url = PlayerByPinUrl + Uri.EscapeDataString(pin);
        string json = await GetJsonAsync(url, token);

        return JsonConvert.DeserializeObject<EGD_Data>(json);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Both name parts are URL-encoded before querying the EGD player-by-name endpoint.
    /// </remarks>
    public async Task<EGD_DataList?> SearchByDataAsync(string lastName, string firstName, CancellationToken token)
    {
        string url = PlayerByDataUrl
            + "lastname=" + Uri.EscapeDataString(lastName)
            + "&name=" + Uri.EscapeDataString(firstName);
        string json = await GetJsonAsync(url, token);

        return JsonConvert.DeserializeObject<EGD_DataList>(json);
    }

    /// <summary>
    /// Downloads and returns the response body for an EGD endpoint.
    /// </summary>
    /// <param name="url">The fully constructed EGD request URL.</param>
    /// <param name="token">The token used to cancel the HTTP request or response read.</param>
    /// <returns>The response body as text.</returns>
    /// <exception cref="HttpRequestException">The HTTP response does not indicate success.</exception>
    /// <exception cref="TaskCanceledException">The request is cancelled by <paramref name="token"/>.</exception>
    private async Task<string> GetJsonAsync(string url, CancellationToken token)
    {
        using HttpResponseMessage response = await _client
            .GetAsync(url, token)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadAsStringAsync(token)
            .ConfigureAwait(false);
    }
}
