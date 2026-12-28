namespace UiSuite;

/// <summary>Who may unlock Windows+ (the same as Mod Tools' DeveloperKeyTrust: keep the two the same, withdrawn ids included): the public half of the key the
/// developer keys are signed with, the fingerprint of the author's own key (it always works), and the ids of keys
/// that were withdrawn.</summary>
internal static class DeveloperKeyTrust
{
    internal const string PublicKey = "8ED73D201396B6245F0DA26F3DDF25A28C4FC53FB0ADCA610D621D9356AEFBFF332588D2C11DC132F979C7FC7026D8E7C192A9A30407786ECDCB800F1AE43D82";
    internal const string OwnerFingerprint = "5621ef295ffac78058716c9a8095db80504b90c1a464924340492b98790b2b13";
    internal static readonly string[] Revoked = {  };
}
