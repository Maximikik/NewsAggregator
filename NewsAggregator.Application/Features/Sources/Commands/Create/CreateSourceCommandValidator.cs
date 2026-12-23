using FluentValidation;
using NewsAggregator.Application.Features.Sources.Create;
using System.Net;
using System.Net.Sockets;

namespace NewsAggregator.Application.Features.Sources.Commands.Create;

internal class CreateSourceCommandValidator
    : AbstractValidator<CreateSourceCommand>
{
    public CreateSourceCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.BaseUrl)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(500)
            .Must(IsHttpUrl)
            .WithMessage("BaseUrl must be a valid HTTP or HTTPS URL.")
            .Must(IsPublicHost)
            .WithMessage("BaseUrl must point to a public host.");
    }

    private static bool IsHttpUrl(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private static bool IsPublicHost(string url)
    {
        try
        {
            var addresses = Dns.GetHostAddresses(new Uri(url).DnsSafeHost);

            return addresses.Length > 0 && addresses.All(IsPublicAddress);
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException)
        {
            // the host does not exist
            return false;
        }
    }

    private static bool IsPublicAddress(IPAddress address)
    {
        // ::ffff:10.0.0.1 is really 10.0.0.1
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return !address.IsIPv6LinkLocal
                   && !address.IsIPv6SiteLocal
                   && !address.IsIPv6UniqueLocal
                   && !address.Equals(IPAddress.IPv6Any);
        }

        var bytes = address.GetAddressBytes();

        return bytes[0] switch
        {
            0 or 10 or 127 => false,
            100 => bytes[1] is < 64 or > 127,
            169 => bytes[1] != 254,
            172 => bytes[1] is < 16 or > 31,
            192 => bytes[1] != 168,
            _ => true
        };
    }
}