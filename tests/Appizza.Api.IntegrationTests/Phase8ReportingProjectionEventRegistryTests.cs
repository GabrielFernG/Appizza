namespace Appizza.Api.IntegrationTests;

public sealed class Phase8ReportingProjectionEventRegistryTests
{
    private static readonly string[] FinancialEventTypes =
    [
        "order-submitted.v1",
        "order-item-cancelled.v1",
        "payment-attempt-approved.v1",
        "refund-completed.v1"
    ];

    [Fact]
    public void FinancialEventsAreRegisteredForProjectionConsumption()
    {
        Assert.All(FinancialEventTypes, eventType =>
            Assert.Contains(eventType, Appizza.Api.Phase4OutboxDispatcher.ReportingProjectionEvents));
    }
}
