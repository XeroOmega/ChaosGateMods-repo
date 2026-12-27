namespace UiSuite;

/// <summary>Who may unlock Windows+ (the same as Mod Tools' DeveloperKeyTrust: keep the two the same, withdrawn ids included): the public half of the key the
/// developer keys are signed with, the fingerprint of the author's own key (it always works), and the ids of keys
/// that were withdrawn.</summary>
internal static class DeveloperKeyTrust
{
    internal const string PublicKey = "A2DF0392153A49CF4CCAB3AE50DE48CB7B3C4422DF185BCA9D0710F3DE5C412948682FB93B7DA0938CE361D61B039DAB62E9ED0CB4B2C94652FF4BC1E749F671";
    internal const string OwnerFingerprint = "fe795042fdf7c089121f3fcd1516d321c2e938eac5ffade435a396c9732e64ae";
    internal static readonly string[] Revoked = {  };
}
