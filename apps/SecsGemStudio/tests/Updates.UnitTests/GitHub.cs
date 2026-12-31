// This Source Code Form is subject to the terms of the MIT License.
// If a copy of the MIT was not distributed with this file, You can obtain one at https://opensource.org/licenses/MIT.
// Copyright (C) Barbatos Labs | Pham The Hung and Barbatos.SecsGem Contributors.
// All Rights Reserved.

using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Barbatos.SecsGemStudio.Updates.UnitTests;

/// <summary>Answers as GitHub does, and remembers what it was asked.</summary>
internal sealed class GitHub : HttpMessageHandler
{
    public const string Files = "https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/download/";

    public Dictionary<string, Func<HttpResponseMessage>> Answers { get; } = [];

    public List<HttpRequestMessage> Questions { get; } = [];

    public GitHub Has(params object[] releases) => Says(ReleaseSource.GitHub.List.AbsoluteUri, () => Text(JsonSerializer.Serialize(releases)));

    public GitHub Says(string address, Func<HttpResponseMessage> answer)
    {
        Answers[address] = answer;
        return this;
    }

    public StudioReleases Ask(string? folder = null) => new(new HttpClient(this), ReleaseSource.GitHub, folder ?? Path.Combine(Path.GetTempPath(), "nothing is put here"));

    public static HttpResponseMessage Text(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    public static HttpResponseMessage Bytes(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    /// <summary>A release as GitHub writes it, with some of what Studio does not read.</summary>
    public static object Release(string tag, byte[]? installer = null, string? name = null, string? body = null, bool draft = false, bool prerelease = false, string? digest = null, string? address = null, string state = "uploaded")
    {
        var file = $"secsgemstudio-{tag.Split('-')[^1]}-setup.exe";
        return new
        {
            id = 7,
            tag_name = tag,
            name,
            body,
            draft,
            prerelease,
            html_url = $"https://github.com/Barbatos-Labs/Barbatos.SecsGem/releases/tag/{tag}",
            published_at = draft ? null : "2027-01-15T08:30:00Z",
            author = new { login = "somebody" },
            assets = installer is null ? [] : new object[]
            {
                new { name = file.Replace("setup.exe", "portable.zip", StringComparison.Ordinal), state, size = 5, digest = "sha256:" + new string('0', 64), browser_download_url = $"{Files}{tag}/portable.zip" },
                new { name = file, state, size = installer.Length, digest = digest ?? $"sha256:{Convert.ToHexStringLower(SHA256.HashData(installer))}", browser_download_url = address ?? $"{Files}{tag}/{file}" },
            },
        };
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Questions.Add(request);
        return Task.FromResult(Answers.TryGetValue(request.RequestUri!.AbsoluteUri, out var answer) ? answer() : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
