// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to reject unspecified and other non-public outbound addresses (2026-12-29).

using System.Net;
using System.Net.Sockets;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Application.Common;

public interface IOutboundEndpointPolicy
{
    bool AllowLoopback { get; }
}

public static class OutboundEndpointValidator
{
    public static Uri Validate(string value, bool allowLoopback)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
        {
            throw new ApplicationException(400, "invalid-endpoint", "The supplier endpoint must be an absolute HTTP(S) URI.");
        }

        Validate(uri, allowLoopback);
        return uri;
    }

    public static void Validate(Uri uri, bool allowLoopback)
    {
        if (uri.Scheme is not ("http" or "https"))
        {
            throw new ApplicationException(400, "invalid-endpoint", "The supplier endpoint must use HTTP or HTTPS.");
        }

        var host = uri.DnsSafeHost.Trim().TrimEnd('.');
        if (host.Equals("metadata.google.internal", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("metadata.azure.internal", StringComparison.OrdinalIgnoreCase))
        {
            throw Forbidden();
        }

        ResolveAndValidate(host, allowLoopback);
    }

    public static IPAddress[] ResolveAndValidate(string host, bool allowLoopback)
    {
        host = host.Trim().TrimEnd('.');
        if (host.Equals("metadata.google.internal", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("metadata.azure.internal", StringComparison.OrdinalIgnoreCase))
        {
            throw Forbidden();
        }

        if (IPAddress.TryParse(host, out var address))
        {
            ValidateAddress(address, allowLoopback);
            return [address];
        }

        IPAddress[] addresses;
        try
        {
            addresses = Dns.GetHostAddresses(host);
        }
        catch (SocketException)
        {
            throw new ApplicationException(400, "invalid-endpoint", "The supplier endpoint host could not be resolved.");
        }

        if (addresses.Length == 0)
        {
            throw new ApplicationException(400, "invalid-endpoint", "The supplier endpoint host could not be resolved.");
        }

        foreach (var resolvedAddress in addresses)
        {
            ValidateAddress(resolvedAddress, allowLoopback);
        }

        return addresses;
    }

    private static void ValidateAddress(IPAddress address, bool allowLoopback)
    {
        address = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        var bytes = address.GetAddressBytes();
        var loopback = IPAddress.IsLoopback(address);
        if (address.Equals(IPAddress.Parse("168.63.129.16")) || address.Equals(IPAddress.Parse("100.100.100.200")))
        {
            throw Forbidden();
        }

        var privateNetwork = address.AddressFamily == AddressFamily.InterNetwork &&
            (bytes[0] == 0 || bytes[0] == 10 || bytes[0] == 127 ||
             (bytes[0] == 100 && bytes[1] is >= 64 and <= 127) ||
             (bytes[0] == 172 && bytes[1] is >= 16 and <= 31) ||
             (bytes[0] == 192 && bytes[1] == 168) ||
             (bytes[0] == 192 && bytes[1] == 0 && bytes[2] is 0 or 2) ||
             (bytes[0] == 198 && bytes[1] is 18 or 19) ||
             (bytes[0] == 198 && bytes[1] == 51 && bytes[2] == 100) ||
             (bytes[0] == 203 && bytes[1] == 0 && bytes[2] == 113) ||
             bytes[0] == 169 && bytes[1] == 254 || bytes[0] >= 224);
        var ipv4CompatibleIpv6 = address.AddressFamily == AddressFamily.InterNetworkV6 && !loopback &&
            bytes.Take(12).All(value => value == 0);
        var documentationIpv6 = address.AddressFamily == AddressFamily.InterNetworkV6 &&
            bytes.Length == 16 && bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] == 0x0d && bytes[3] == 0xb8;
        var privateIpv6 = address.AddressFamily == AddressFamily.InterNetworkV6 &&
            (address.Equals(IPAddress.IPv6Any) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal ||
             address.IsIPv6Multicast || ipv4CompatibleIpv6 || documentationIpv6 || (bytes[0] & 0xfe) == 0xfc || bytes[0] == 0xfd);
        if (loopback ? !allowLoopback : privateNetwork || privateIpv6)
        {
            throw Forbidden();
        }
    }

    private static ApplicationException Forbidden() => new(403, "endpoint_not_allowed",
        "The supplier endpoint resolves to a loopback, private, link-local, or metadata address.");
}
