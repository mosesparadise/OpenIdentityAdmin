using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Verifies the finite backchannel form before credential-free device registration or polling can reach native validation.</summary>
public sealed class DeviceRequestTests
{
    private const string Path = "/connect/device";
    private const string TokenPath = "/connect/token";
    private const string Https = "https";
    private const string Http = "http";
    private const string SubPath = "/tenant";
    private const string Query = "?page=1";
    private const string Client = "device-service";
    private const string Code = "device-code";
    private const int OversizeCodeLength = 4097;
    private const string Additional = "extra";
    private const string BlankClient = " ";
    private const string FileName = "upload";

    /// <summary>Requires a literal HTTPS endpoint observed with matching path, raw target, empty path base and no query.</summary>
    [Theory]
    [InlineData(Https, "", Path, "", Path, true)]
    [InlineData(Http, "", Path, "", Path, false)]
    [InlineData(Https, SubPath, Path, "", Path, false)]
    [InlineData(Https, "", TokenPath, "", Path, false)]
    [InlineData(Https, "", Path, Query, Path, false)]
    [InlineData(Https, "", Path, "", TokenPath, false)]
    public void Given_DeviceRequest_When_TargetIsChecked_Then_OnlyTheConfiguredHttpsTargetMatches(string scheme, string prefix, string path, string query, string raw, bool expected)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = scheme;
        http.Request.PathBase = prefix;
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(query);
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = raw;
        Assert.Equal(expected, DeviceEndpoint.MatchesTarget(http, Path));
    }

    /// <summary>A successful parse preserves the exact scope or code. Wrong operation, field shape or caller identity refuses the form.</summary>
    [Theory]
    [InlineData(false, FormChange.None, true)]
    [InlineData(true, FormChange.None, true)]
    [InlineData(false, FormChange.Absent, false)]
    [InlineData(false, FormChange.MissingField, false)]
    [InlineData(false, FormChange.UnexpectedName, false)]
    [InlineData(false, FormChange.DuplicateValue, false)]
    [InlineData(false, FormChange.EmptyValue, false)]
    [InlineData(true, FormChange.LongCode, false)]
    [InlineData(false, FormChange.WhitespaceClient, false)]
    [InlineData(false, FormChange.FilePart, false)]
    [InlineData(false, FormChange.InvalidScopes, false)]
    [InlineData(true, FormChange.OtherGrant, false)]
    public void Given_DeviceForm_When_NativeRequestIsRead_Then_OnlyItsOwnScalarsAreAdmitted(bool poll, FormChange change, bool expected)
    {
        var request = new OpenIddictRequest();
        var fields = new Dictionary<string, StringValues> { [Parameters.ClientId] = Client };
        var value = poll ? Parameters.DeviceCode : Parameters.Scope;
        fields[value] = poll ? Code : Scopes.OpenId;
        if (poll)
        {
            fields[Parameters.GrantType] = GrantTypes.DeviceCode;
        }
        var form = BuildForm(fields, value, change);
        Assert.Equal(expected, DeviceEndpoint.TryReadForm(form, request, poll));
        if (expected)
        {
            Assert.Equal(Client, request.ClientId);
            Assert.Equal(poll ? Code : null, request.DeviceCode);
            Assert.Equal(poll ? null : Scopes.OpenId, request.Scope);
        }
    }

    /// <summary>Changes one part of an otherwise valid request without depending on the production form field inventory.</summary>
    private static FormCollection? BuildForm(Dictionary<string, StringValues> fields, string name, FormChange change)
    {
        var files = new FormFileCollection();
        switch (change)
        {
            case FormChange.Absent:
                return null;
            case FormChange.MissingField:
                fields.Remove(name);
                break;
            case FormChange.UnexpectedName:
                fields.Remove(name);
                fields[Additional] = Code;
                break;
            case FormChange.DuplicateValue:
                fields[name] = new StringValues([Code, Code]);
                break;
            case FormChange.EmptyValue:
                fields[name] = string.Empty;
                break;
            case FormChange.LongCode:
                fields[name] = new string('x', OversizeCodeLength);
                break;
            case FormChange.WhitespaceClient:
                fields[Parameters.ClientId] = BlankClient;
                break;
            case FormChange.FilePart:
                files.Add(new FormFile(Stream.Null, 0, 0, FileName, FileName));
                break;
            case FormChange.InvalidScopes:
                fields[name] = Scopes.OfflineAccess;
                break;
            case FormChange.OtherGrant:
                fields[Parameters.GrantType] = GrantTypes.ClientCredentials;
                break;
        }
        return new FormCollection(fields, files);
    }

    /// <summary>Identifies the field or property varied in each form contract check.</summary>
    public enum FormChange
    {
        None, Absent, MissingField, UnexpectedName, DuplicateValue, EmptyValue, LongCode, WhitespaceClient, FilePart, InvalidScopes, OtherGrant
    }
}
