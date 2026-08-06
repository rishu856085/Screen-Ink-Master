using System;
using ScreenInkMaster.Licensing;
using Xunit;

namespace ScreenInkMaster.Tests
{
    public sealed class LicenseWorkspacePolicyTests
    {
        private static LicenseSnapshot Snapshot(
            LicenseAccessState state,
            bool active,
            bool trial)
        {
            return new LicenseSnapshot(
                state,
                state != LicenseAccessState.DevelopmentUnpackaged,
                active,
                trial,
                null,
                DateTimeOffset.UtcNow,
                state.ToString(),
                "TEST");
        }

        [Fact]
        public void ShouldEnableWorkspace_Null_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldEnableWorkspace(null));
        }

        [Theory]
        [InlineData(LicenseAccessState.Purchased, true, false)]
        [InlineData(LicenseAccessState.TrialActive, true, true)]
        [InlineData(
            LicenseAccessState.DevelopmentUnpackaged,
            false,
            false)]
        public void ShouldEnableWorkspace_AccessState_ReturnsTrue(
            LicenseAccessState state,
            bool active,
            bool trial)
        {
            Assert.True(
                LicenseWorkspacePolicy.ShouldEnableWorkspace(
                    Snapshot(state, active, trial)));
        }

        [Theory]
        [InlineData(LicenseAccessState.LicenseRequired)]
        [InlineData(LicenseAccessState.VerificationUnavailable)]
        [InlineData(LicenseAccessState.Unknown)]
        public void ShouldEnableWorkspace_NoAccess_ReturnsFalse(
            LicenseAccessState state)
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldEnableWorkspace(
                    Snapshot(state, false, false)));
        }

        [Fact]
        public void ShouldOpenGate_NoAccessAndNoGate_ReturnsTrue()
        {
            Assert.True(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.LicenseRequired,
                        false,
                        false),
                    false,
                    false));
        }

        [Fact]
        public void ShouldOpenGate_ExistingGate_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.LicenseRequired,
                        false,
                        false),
                    true,
                    false));
        }

        [Fact]
        public void ShouldOpenGate_Shutdown_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.LicenseRequired,
                        false,
                        false),
                    false,
                    true));
        }

        [Fact]
        public void ShouldOpenGate_AccessGranted_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.TrialActive,
                        true,
                        true),
                    false,
                    false));
        }

        [Fact]
        public void ShouldOpenGate_Null_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldOpenGate(null, false, false));
        }

        [Fact]
        public void ShouldOpenGate_VerificationUnavailable_ReturnsTrue()
        {
            Assert.True(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.VerificationUnavailable,
                        false,
                        false),
                    false,
                    false));
        }

        [Fact]
        public void ShouldOpenGate_DevelopmentUnpackaged_ReturnsFalse()
        {
            Assert.False(
                LicenseWorkspacePolicy.ShouldOpenGate(
                    Snapshot(
                        LicenseAccessState.DevelopmentUnpackaged,
                        false,
                        false),
                    false,
                    false));
        }
    }
}
