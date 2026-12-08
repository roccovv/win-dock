# Run after a Release build using Windows PowerShell.
$ErrorActionPreference = 'Stop'
Add-Type -ReferencedAssemblies 'System.Net.Http' -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

public sealed class ReleaseResponses : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> responses = new Queue<HttpResponseMessage>();
    public readonly List<string> Requests = new List<string>();

    public void Add(int status, string json, string location)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status);
        if (json != null) response.Content = new StringContent(json);
        if (!String.IsNullOrEmpty(location)) response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        responses.Enqueue(response);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.Method + " " + request.RequestUri.AbsoluteUri);
        return Task.FromResult(responses.Dequeue());
    }
}
'@
$project = Split-Path -Parent $PSScriptRoot
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $project 'bin\Release\net48\PebbleDock.exe'))
$checker = $assembly.GetType('PebbleDock.GitHubUpdates')
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$method = $checker.GetMethod('CheckAsync', $flags)
$baseUrl = 'https://github.com/roccovv/win-dock/releases'
function Check($condition, [string]$failure) { if (!$condition) { throw $failure } }
function ReadRelease($handler) {
    $client = [System.Net.Http.HttpClient]::new($handler)
    try {
        $task = $method.Invoke($null, @($client, [Threading.CancellationToken]::None))
        return $task.GetAwaiter().GetResult()
    } finally { $client.Dispose() }
}

$handler = New-Object ReleaseResponses
$handler.Add(200, '{"tag_name":"v1.10.0"}', $null)
$release = ReadRelease $handler
Check ($release.Version -gt [Version]'1.9.0' -and $release.Page.AbsoluteUri -eq "$baseUrl/tag/v1.10.0") 'Expected numeric version comparison and the matching release page'
Check ($handler.Requests[0] -eq 'GET https://api.github.com/repos/roccovv/win-dock/releases/latest') 'Unexpected release API'

$handler = New-Object ReleaseResponses
$handler.Add(404, '{}', $null)
Check ($null -eq (ReadRelease $handler)) 'Expected an empty result when there is no public release'

foreach ($status in 403, 429) {
    $handler = New-Object ReleaseResponses
    $handler.Add($status, '{}', $null)
    $handler.Add(302, $null, "$baseUrl/tag/v2.0.0")
    $release = ReadRelease $handler
    Check ($release.Version -eq [Version]'2.0.0' -and $handler.Requests[1] -eq "HEAD $baseUrl/latest") 'The rate-limit fallback did not return the latest tag'
}

$handler = New-Object ReleaseResponses
$handler.Add(403, '{}', $null)
$handler.Add(302, $null, $baseUrl)
Check ($null -eq (ReadRelease $handler)) 'An empty release page was treated as a version'

$handler = New-Object ReleaseResponses
$handler.Add(403, '{}', $null)
$handler.Add(302, $null, 'https://example.org/roccovv/win-dock/releases/tag/v2.0.0')
$rejected = $false
try { ReadRelease $handler | Out-Null }
catch { $rejected = $_.Exception.InnerException -is [System.Net.Http.HttpRequestException] }
Check $rejected 'Expected to reject a redirect outside GitHub'

$handler = New-Object ReleaseResponses
$handler.Add(200, '{"tag_name":"v1.1.1-beta"}', $null)
$rejected = $false
try { ReadRelease $handler | Out-Null }
catch { $rejected = $_.Exception.InnerException -is [IO.InvalidDataException] }
Check $rejected 'A non-stable tag was accepted as a stable release'
Write-Host 'PASS GitHub release lookup, numeric version comparison, missing releases, and rate-limit fallback'
