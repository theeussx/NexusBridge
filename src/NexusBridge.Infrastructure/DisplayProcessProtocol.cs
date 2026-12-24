using System.Globalization;
using System.Text.RegularExpressions;
using NexusBridge.Abstractions;

namespace NexusBridge.Infrastructure;

public sealed partial class DisplayProcessProtocol(string endpoint)
{
    private readonly object _sync = new();
    private AndroidClientState _client = AndroidClientState.Connecting;
    private DisplayStream? _stream;
    private string? _code;

    public (AndroidClientState Client, DisplayStream? Stream, string? Code) Snapshot()
    {
        lock (_sync)
            return (_client, _stream, _code);
    }

    public bool TakePairingCode(string code)
    {
        lock (_sync)
        {
            if (_code is null || _code != code)
                return false;
            _code = null;
            _client = AndroidClientState.Negotiating;
            return true;
        }
    }

    internal (EngineState? State, string? LogLine) Observe(string line)
    {
        lock (_sync)
        {
            var match = UpstreamLog().Match(line);
            if (!match.Success)
                return (null, PrivateLine().IsMatch(line) ? null : line);

            var message = match.Groups["message"].Value;
            if (message == "connected to " + endpoint)
            {
                _client = AndroidClientState.Negotiating;
                _code = null;
                return (EngineState.Connecting, "Socket local conectado. Aguardando resposta do cliente Android.");
            }

            var pairing = Pairing().Match(message);
            if (pairing.Success && _client == AndroidClientState.Negotiating)
            {
                _client = AndroidClientState.Pairing;
                _code = pairing.Groups["code"].Value;
                return (EngineState.Connecting, "O cliente solicitou comparação do código de pareamento.");
            }

            if (_client == AndroidClientState.Negotiating &&
                message.StartsWith("handshake ok: device=", StringComparison.Ordinal))
            {
                _client = AndroidClientState.Responding;
                return (EngineState.Connecting, "Cliente Android respondeu. Aguardando configuração do vídeo.");
            }

            var config = Config().Match(message);
            if (config.Success && _client is AndroidClientState.Responding or AndroidClientState.Confirmed &&
                uint.TryParse(config.Groups["id"].Value, out var id) && id != 0 &&
                int.TryParse(config.Groups["w"].Value, out var width) && width is > 0 and <= ushort.MaxValue &&
                int.TryParse(config.Groups["h"].Value, out var height) && height is > 0 and <= ushort.MaxValue &&
                int.TryParse(config.Groups["fps"].Value, out var fps) && fps is > 0 and <= 120 &&
                byte.TryParse(config.Groups["flags"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var flags))
            {
                const int mirror = 1 << 3;
                const int audio = 1 << 1;
                var mode = (flags & mirror) != 0 ? DisplayMode.Mirroring
                    : message.Contains(" [Virtual Display Driver] (extended) via ", StringComparison.Ordinal)
                        ? DisplayMode.VirtualMonitor : DisplayMode.Unknown;
                _stream = new DisplayStream(mode, width, height, fps, (flags & audio) != 0);
                _client = AndroidClientState.Confirmed;
                _code = null;
                return (EngineState.Streaming, $"CONFIG stream={id} {width}x{height}@{fps}, modo {mode}.");
            }

            return (null, PrivateLine().IsMatch(message) ? null : line);
        }
    }

    internal static string FailureHint(AndroidClientState client) => client switch
    {
        AndroidClientState.AwaitingApp or AndroidClientState.Connecting =>
            "Abra o cliente Nexus Bridge ou Use That Screen no Android.",
        AndroidClientState.Pairing =>
            "Compare o código nos dois aparelhos e responda ao pareamento.",
        AndroidClientState.Negotiating =>
            "O socket abriu sem confirmação. Abra o cliente no Android e verifique o pareamento.",
        AndroidClientState.Responding =>
            "O cliente respondeu, mas o vídeo não foi configurado. Verifique o modo de tela e o encoder.",
        _ => "A transmissão de tela foi interrompida. Confira o cabo USB e o cliente Android."
    };

    [GeneratedRegex(@"^\d{2}:\d{2}:\d{2}\.\d{3} (?:INFO |WARN |DEBUG) (?<message>.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex UpstreamLog();

    [GeneratedRegex(@"^pairing code (?<code>[0-9]{6})$", RegexOptions.CultureInvariant)]
    private static partial Regex Pairing();

    [GeneratedRegex(@"^CONFIG stream=(?<id>[0-9]+) (?<w>[0-9]+)x(?<h>[0-9]+)@(?<fps>[0-9]+) (?:H\.264|HEVC|AV1) [0-9]+ kbps flags=0x(?<flags>[0-9a-f]{1,2}) logical=[0-9]+x[0-9]+ caps=0x[0-9a-f]+ hw=(?:true|false) source=.+$", RegexOptions.CultureInvariant)]
    private static partial Regex Config();

    [GeneratedRegex(@"pairing code|paired with|forgetting device|host\.json|DEVICE_INFO|handshake ok: device=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PrivateLine();
}
