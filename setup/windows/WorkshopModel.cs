using System;
using System.Collections.Generic;
using System.Linq;
using Org.BouncyCastle.Math.EC.Rfc8032;

namespace KeroseneSetup
{
    sealed class WorkshopFile
    {
        public string Path, Hash;
        public long Size;
    }

    sealed class WorkshopItem
    {
        // Latest, Staff and Checked describe the public listing. Only Version describes
        // the actual package in the signed catalogue and may be used for installation.
        public string Id, Kind, Name, Author, Summary, Version, Latest, Minimum, Updated, Tags, Source, AddonId;
        public int Api;
        public long Downloads, Sequence;
        public bool Staff, Checked, SourceOnly;
        public string[] Targets = new string[0], Swatches = new string[0], Requires = new string[0];
        public byte[] CatalogBytes, SignatureText;
        public Dictionary<string, byte[]> Data = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        public List<WorkshopFile> Files = new List<WorkshopFile>();
        public bool Local { get { return Source != null; } }
        public bool Available { get { return Local || !String.IsNullOrEmpty(Version); } }
        public long Bytes { get { return Files.Count == 0 ? Data.Values.Sum(b => (long)b.Length) : Files.Sum(f => f.Size); } }
    }

    sealed class WorkshopOptions
    {
        public List<WorkshopItem> Items = new List<WorkshopItem>();
        public WorkshopItem Active;
        public string ActiveFile;
        public bool? Consent, CheckStart, AutoThemes;
    }

    static class WorkshopSignature
    {
        // Public verification key from src/workshop_keys.inc. Never trust a key supplied by a response.
        static readonly byte[] Key = Convert.FromBase64String("ukFKAFmHyaqxjc1akafgTHp5GwpX8afl1u8HgAU24s8=");
        public static bool Verify(byte[] body, byte[] sig)
        {
            return body != null && sig != null && sig.Length == Ed25519.SignatureSize &&
                Ed25519.Verify(sig, 0, Key, 0, body, 0, body.Length);
        }
    }
}
