using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Checks the native authentication receipt required before either human approval handler may start a write.</summary>
public sealed class DeviceVerificationReceiptTests
{
    /// <summary>Only completed user-code authentication inside the original owned write phase supplies an approval receipt.</summary>
    [Theory]
    [InlineData(ReceiptChange.None)]
    [InlineData(ReceiptChange.OtherEndpoint)]
    [InlineData(ReceiptChange.OtherOwner)]
    [InlineData(ReceiptChange.NoWritePhase)]
    [InlineData(ReceiptChange.MissingReceipt)]
    [InlineData(ReceiptChange.Rejected)]
    [InlineData(ReceiptChange.Handled)]
    [InlineData(ReceiptChange.Skipped)]
    [InlineData(ReceiptChange.MissingUser)]
    [InlineData(ReceiptChange.OtherTransaction)]
    [InlineData(ReceiptChange.OtherTokenType)]
    public async Task Given_DeviceApproval_When_AuthenticationReceiptIsRead_Then_OnlyTheOriginalCompletedVerificationIsAccepted(ReceiptChange change)
    {
        await using var storage = new StorageRequestProbe();
        var request = new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken);
        await request.RunAsync(storage.Factory, async (scope, token) =>
        {
            await using var phase = change == ReceiptChange.NoWritePhase ? null : scope.Owner.CreateTransaction();
            await using var foreign = change == ReceiptChange.OtherOwner ? await ProtocolStorageScope.OpenAsync(storage.Factory, token) : null;
            var user = new ClaimsPrincipal(new ClaimsIdentity()).SetTokenType(change == ReceiptChange.OtherTokenType ? TokenTypeIdentifiers.AccessToken : TokenTypeIdentifiers.Private.UserCode);
            var context = Receipt(user, change);
            if (change == ReceiptChange.None)
            {
                var receipt = BoundDeviceApproval.RequireVerification(context, scope.Owner);
                Assert.Same(scope, receipt.Storage.Scope);
                Assert.Same(user, receipt.User);
            }
            else
            {
                Assert.Throws<InvalidOperationException>(() => BoundDeviceApproval.RequireVerification(context, foreign?.Owner ?? scope.Owner));
            }
            return true;
        });
    }

    /// <summary>Builds the native account decision and records its library authentication result on the issuing transaction.</summary>
    private static OpenIddictServerEvents.ProcessSignInContext Receipt(ClaimsPrincipal user, ReceiptChange change)
    {
        var transaction = new OpenIddictServerTransaction
        {
            EndpointType = change == ReceiptChange.OtherEndpoint ? OpenIddictServerEndpointType.Token : OpenIddictServerEndpointType.EndUserVerification
        };
        var auth = new OpenIddictServerEvents.ProcessAuthenticationContext(change == ReceiptChange.OtherTransaction ? new OpenIddictServerTransaction() : transaction)
        {
            UserCodePrincipal = change == ReceiptChange.MissingUser ? null : user
        };
        switch (change)
        {
            case ReceiptChange.Rejected:
                auth.Reject();
                break;
            case ReceiptChange.Handled:
                auth.HandleRequest();
                break;
            case ReceiptChange.Skipped:
                auth.SkipRequest();
                break;
        }
        if (change != ReceiptChange.MissingReceipt)
        {
            transaction.SetProperty(typeof(OpenIddictServerEvents.ProcessAuthenticationContext).FullName!, auth);
        }
        return new(transaction);
    }

    /// <summary>Varies one required property of the transaction, write phase or native receipt.</summary>
    public enum ReceiptChange
    {
        None, OtherEndpoint, OtherOwner, NoWritePhase, MissingReceipt, Rejected, Handled, Skipped, MissingUser, OtherTransaction, OtherTokenType
    }
}
