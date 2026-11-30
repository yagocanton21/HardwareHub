using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using HardwareHub.Services;
using Xunit;

namespace HardwareHub.Tests
{
    public class DownloadSecurityTests
    {
        [Fact]
        public async Task FileMatchesSha256_AcceptsOnlyTheExactHash()
        {
            string file = Path.GetTempFileName();
            try
            {
                byte[] content = { 1, 2, 3, 4 };
                await File.WriteAllBytesAsync(file, content);
                string hash = Convert.ToHexString(SHA256.HashData(content));

                Assert.True(await UpdateService.FileMatchesSha256Async(file, hash.ToLowerInvariant()));
                Assert.False(await UpdateService.FileMatchesSha256Async(file, new string('0', 64)));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public async Task FetchExpectedSha256_ReadsTheLineOfTheRequestedAsset()
        {
            string hash = new string('a', 64);
            var updater = new UpdateService(new FixedHandler($"{new string('b', 64)}  Outro.exe\r\n{hash}  HardwareHub.exe\r\n"));

            Assert.Equal(hash, await updater.FetchExpectedSha256Async("https://example.invalid/SHA256SUMS.txt", "HardwareHub.exe", null));
            Assert.Null(await updater.FetchExpectedSha256Async("https://example.invalid/SHA256SUMS.txt", "Ausente.exe", null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("https://example.invalid/SHA256SUMS.txt")]
        public async Task DownloadAndInstallUpdate_RefusesWhenNoHashIsAvailable(string? sumsUrl)
        {
            var updater = new UpdateService(new FixedHandler("", HttpStatusCode.NotFound));

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => updater.DownloadAndInstallUpdateAsync(
                "https://example.invalid/HardwareHub.exe", new Progress<double>(), sha256SumsUrl: sumsUrl));

            Assert.Contains("SHA-256", error.Message);
        }

        [Fact]
        public async Task SignatureVerifier_RejectsUnsignedFilesAndOtherPublishers()
        {
            string file = Path.Combine(Path.GetTempPath(), $"hh_unsigned_{Guid.NewGuid():N}.exe");
            try
            {
                await File.WriteAllTextAsync(file, "not signed");
                Assert.False(await SignatureVerifier.IsSignedByAsync(file, "Microsoft Corporation"));
            }
            finally
            {
                File.Delete(file);
            }

            Assert.True(SignatureVerifier.SubjectHasOrganization("CN=namazso.eu, O=namazso, C=HU", "namazso"));
            Assert.False(SignatureVerifier.SubjectHasOrganization("CN=x, O=namazso evil, C=HU", "namazso"));
            Assert.False(SignatureVerifier.SubjectHasOrganization("CN=Microsoft Corporation, O=Other", "Microsoft Corporation"));
        }

        [Fact]
        public async Task SignatureVerifier_AcceptsTheBundledPawnIOInstaller()
        {
            using var resource = typeof(UpdateService).Assembly.GetManifestResourceStream(
                typeof(UpdateService).Assembly.GetManifestResourceNames().Single(n => n.EndsWith("PawnIO_setup.exe")))!;
            string file = Path.Combine(Path.GetTempPath(), $"hh_signed_{Guid.NewGuid():N}.exe");
            try
            {
                using (var output = File.Create(file))
                    await resource.CopyToAsync(output);

                Assert.True(await SignatureVerifier.IsSignedByAsync(file, "namazso"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        private sealed class FixedHandler : HttpMessageHandler
        {
            private readonly string _body;
            private readonly HttpStatusCode _status;

            public FixedHandler(string body, HttpStatusCode status = HttpStatusCode.OK)
            {
                _body = body;
                _status = status;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(new HttpResponseMessage(_status) { Content = new StringContent(_body) });
        }
    }
}
