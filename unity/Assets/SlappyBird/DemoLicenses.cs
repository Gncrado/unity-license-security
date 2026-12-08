using System;
using System.Collections.Generic;

namespace SlappyBird
{
    public enum LicenseDecision
    {
        Missing,
        Rejected,
        Accepted
    }

    public static class DemoLicenses
    {
        private const string GameProduct = "SLAPPYBIRD";

        private sealed class License
        {
            public readonly string ProductId;
            public readonly DateTimeOffset ExpiresAtUtc;

            public License(string productId, DateTimeOffset expiresAtUtc)
            {
                ProductId = productId;
                ExpiresAtUtc = expiresAtUtc;
            }
        }

        private static readonly Dictionary<string, License> Licenses =
            new Dictionary<string, License>(StringComparer.OrdinalIgnoreCase)
            {
                { "SB-DEMO", new License(GameProduct, new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero)) },
                { "SB-EXPIRED", new License(GameProduct, new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero)) },
                { "OTHER-DEMO", new License("OTHER-GAME", new DateTimeOffset(2099, 1, 1, 0, 0, 0, TimeSpan.Zero)) }
            };

        public static LicenseDecision Validate(string code, DateTimeOffset utcNow)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return LicenseDecision.Missing;
            }

            if (Licenses.TryGetValue(code.Trim(), out License license) &&
                license.ProductId == GameProduct &&
                utcNow < license.ExpiresAtUtc)
            {
                return LicenseDecision.Accepted;
            }

            return LicenseDecision.Rejected;
        }
    }
}
