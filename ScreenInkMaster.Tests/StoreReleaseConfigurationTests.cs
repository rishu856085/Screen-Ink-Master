using ScreenInkMaster.Configuration;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public sealed class StoreReleaseConfigurationTests
    {
        [Fact]
        public void Release_IsFree()
        {
            Assert.True(StoreReleaseConfiguration.IsFree);
        }

        [Fact]
        public void Release_DoesNotRequirePurchase()
        {
            Assert.False(StoreReleaseConfiguration.RequiresPurchase);
        }

        [Fact]
        public void Release_HasNoTrial()
        {
            Assert.False(StoreReleaseConfiguration.HasTrial);
        }

        [Fact]
        public void Release_HasNoSubscription()
        {
            Assert.False(StoreReleaseConfiguration.HasSubscription);
        }

        [Fact]
        public void Release_HasNoAddOns()
        {
            Assert.False(StoreReleaseConfiguration.HasAddOns);
        }

        [Fact]
        public void Description_StatesFreeAccess()
        {
            Assert.Contains(
                "without purchase",
                StoreReleaseConfiguration.Description);
        }
    }
}
