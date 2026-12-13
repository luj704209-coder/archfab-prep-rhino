using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ArchFabPrep.Licensing
{
    public class LicenseStatus
    {
        public bool IsProActive;
        public string Mode;
        public string MaskedKey;
        public string Message;
        public DateTime? ValidatedAtUtc;
    }

    public static class PolarLicenseService
    {
        public const int FreeBatchPartLimit = 12;
        public const string DefaultCheckoutUrl = "https://luj704209-coder.github.io/archfab-prep-rhino/";
        public const string PolarValidateUrl = "https://api.polar.sh/v1/customer-portal/license-keys/validate";
        public const string DefaultOrganizationId = "ARCHFAB_POLAR_ORG_PENDING";

        private static string GetDataDir()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "ArchFabPrep");
        }

        private static string GetLicensePath()
        {
            return Path.Combine(GetDataDir(), "license.json");
        }

        private static string GetOrgId()
        {
            string envOrg = Environment.GetEnvironmentVariable("ARCHFAB_POLAR_ORG_ID");
            if (!string.IsNullOrEmpty(envOrg))
                return envOrg.Trim();

            string cfgPath = Path.Combine(GetDataDir(), "config.json");
            if (File.Exists(cfgPath))
            {
                string txt = File.ReadAllText(cfgPath, Encoding.UTF8);
                Match m = Regex.Match(txt, "\"organization_id\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success && !string.IsNullOrEmpty(m.Groups[1].Value))
                    return m.Groups[1].Value.Trim();
            }
            return DefaultOrganizationId;
        }

        public static string MaskKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            string k = key.Trim();
            if (k.Length <= 8) return "****";
            return k.Substring(0, 4) + "..." + k.Substring(k.Length - 4);
        }

        public static string BuildValidatePayloadJson(string licenseKey, string orgId)
        {
            string cleanKey = EscapeJson(licenseKey.Trim());
            string cleanOrg = EscapeJson(orgId.Trim());
            return "{\"key\":\"" + cleanKey + "\",\"organization_id\":\"" + cleanOrg + "\"}";
        }

        public static bool IsPolarGrantedResponse(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            Match statusMatch = Regex.Match(json, "\"status\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            if (!statusMatch.Success) return false;
            string status = statusMatch.Groups[1].Value.Trim().ToLowerInvariant();
            if (status != "granted") return false;

            Match expMatch = Regex.Match(json, "\"expires_at\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            if (expMatch.Success)
            {
                DateTime expUtc;
                if (DateTime.TryParse(expMatch.Groups[1].Value, out expUtc))
                {
                    if (expUtc.ToUniversalTime() < DateTime.UtcNow)
                        return false;
                }
            }
            return true;
        }

        public static LicenseStatus GetCurrentStatus()
        {
            string path = GetLicensePath();
            if (!File.Exists(path))
            {
                return new LicenseStatus
                {
                    IsProActive = false,
                    Mode = "Free Trial (<= " + FreeBatchPartLimit + " parts/batch)",
                    MaskedKey = "",
                    Message = "Free tier active: unlimited ArchFabClean/ArchFabTopo, plus <= " + FreeBatchPartLimit + " parts per Unroll/Nest batch. Get Pro key at " + DefaultCheckoutUrl
                };
            }

            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                Match keyM = Regex.Match(raw, "\"key\"\\s*:\\s*\"([^\"]+)\"");
                Match tsM = Regex.Match(raw, "\"validated_utc\"\\s*:\\s*\"([^\"]+)\"");
                Match statusM = Regex.Match(raw, "\"status\"\\s*:\\s*\"([^\"]+)\"");

                if (keyM.Success && statusM.Success && statusM.Groups[1].Value == "granted")
                {
                    DateTime valUtc = DateTime.UtcNow;
                    if (tsM.Success)
                        DateTime.TryParse(tsM.Groups[1].Value, out valUtc);

                    double ageDays = (DateTime.UtcNow - valUtc.ToUniversalTime()).TotalDays;
                    if (ageDays <= 35.0)
                    {
                        return new LicenseStatus
                        {
                            IsProActive = true,
                            Mode = "Pro Licensed",
                            MaskedKey = MaskKey(keyM.Groups[1].Value),
                            ValidatedAtUtc = valUtc,
                            Message = "ArchFabPrep Pro active (" + MaskKey(keyM.Groups[1].Value) + ")."
                        };
                    }

                    LicenseStatus refreshed = ActivateKey(keyM.Groups[1].Value);
                    if (refreshed.IsProActive)
                        return refreshed;
                }
            }
            catch
            {
            }

            return new LicenseStatus
            {
                IsProActive = false,
                Mode = "Free Trial (<= " + FreeBatchPartLimit + " parts/batch)",
                MaskedKey = "",
                Message = "No active Pro license cached. Run ArchFabLicense to activate."
            };
        }

        public static LicenseStatus ActivateKey(string licenseKey)
        {
            if (string.IsNullOrEmpty(licenseKey) || licenseKey.Trim().Length < 8)
            {
                return new LicenseStatus
                {
                    IsProActive = false,
                    Mode = "Free Trial",
                    Message = "Invalid key format."
                };
            }

            string orgId = GetOrgId();
            if (orgId == DefaultOrganizationId)
            {
                return new LicenseStatus
                {
                    IsProActive = false,
                    Mode = "Free Trial",
                    Message = "Polar organization ID not yet configured in this build. Set ARCHFAB_POLAR_ORG_ID or update to the release build from " + DefaultCheckoutUrl
                };
            }

            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(PolarValidateUrl);
                req.Method = "POST";
                req.ContentType = "application/json";
                req.Accept = "application/json";
                req.Timeout = 15000;

                string payload = BuildValidatePayloadJson(licenseKey, orgId);
                byte[] bytes = Encoding.UTF8.GetBytes(payload);
                req.ContentLength = bytes.Length;
                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(bytes, 0, bytes.Length);
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    if (IsPolarGrantedResponse(body))
                    {
                        SaveCachedLicense(licenseKey.Trim(), orgId);
                        return new LicenseStatus
                        {
                            IsProActive = true,
                            Mode = "Pro Licensed",
                            MaskedKey = MaskKey(licenseKey),
                            ValidatedAtUtc = DateTime.UtcNow,
                            Message = "Pro license verified and activated via Polar (" + MaskKey(licenseKey) + ")."
                        };
                    }
                    return new LicenseStatus
                    {
                        IsProActive = false,
                        Mode = "Free Trial",
                        Message = "License key was not granted/active."
                    };
                }
            }
            catch (WebException wex)
            {
                return new LicenseStatus
                {
                    IsProActive = false,
                    Mode = "Free Trial",
                    Message = "License validation error: " + wex.Message
                };
            }
        }

        private static void SaveCachedLicense(string key, string orgId)
        {
            string dir = GetDataDir();
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            string json = "{\"key\":\"" + EscapeJson(key) + "\",\"organization_id\":\"" + EscapeJson(orgId) + "\",\"status\":\"granted\",\"validated_utc\":\"" + DateTime.UtcNow.ToString("o") + "\"}";
            File.WriteAllText(GetLicensePath(), json, Encoding.UTF8);
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
