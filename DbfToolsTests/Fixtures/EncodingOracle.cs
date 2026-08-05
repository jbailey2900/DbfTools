using System.Text;

#if NET10_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif

namespace DbfToolsTests.Fixtures
{
    /// <summary>
    /// The independent, hand-authored BCL oracle that breaks the circularity of testing
    /// <see cref="DbfTools.Encodings.SingleByteEncoding"/> against itself. This class exists to
    /// answer one question: "does the hand-committed <c>char[256]</c> table decode/encode exactly
    /// like an independent BCL codepage implementation?" -- and it must answer that question
    /// WITHOUT trusting <c>SingleByteEncoding</c>, <c>CodePageTables</c>, or any other
    /// <c>DbfTools</c> type.
    ///
    /// HARD RULES (violating either restores the exact circularity this file exists to break):
    ///  - This class must NEVER call into <c>DbfTools.Encodings.SingleByteEncoding</c>,
    ///    <c>DbfTools.Encodings.CodePageTables</c>, or any other <c>DbfTools</c> type.
    ///  - <see cref="Strict"/> must NEVER be replaced with the single-argument
    ///    <see cref="Encoding.GetEncoding(int)"/> overload. That overload installs Windows'
    ///    best-fit substitution as the default <c>EncoderFallback</c> (e.g. U+0100 would encode to
    ///    0x41, the ASCII letter 'A', instead of 0x3F) -- comparing against it produces false test
    ///    failures on every character that has a "reasonable" best-fit substitute.
    ///
    /// On the net10.0 leg, the BCL does not ship legacy codepages (cp1252/cp437/cp850) by default --
    /// <see cref="Encoding.GetEncoding(int)"/> throws <see cref="NotSupportedException"/> without a
    /// registered provider. <see cref="RegisterCodePagesProvider"/> registers
    /// <c>CodePagesEncodingProvider.Instance</c> unconditionally and as early as possible via a
    /// module initializer, TFM-conditioned to net10.0 only (net48's BCL has these codepages
    /// natively and never needs the provider).
    ///
    /// No test in this project asserts the "throws without a registered provider" behavior.
    /// <c>Encoding.RegisterProvider</c> is process-global, idempotent, and has no unregister API --
    /// once any test in this process registers the provider, it stays registered for every
    /// subsequent test regardless of MSTest's (unspecified) class-execution order. A test asserting
    /// the un-registered behavior would be order-dependent inside the shared test host. That fact is
    /// already the empirically-verified, recorded justification for this phase's existence
    /// (REQUIREMENTS.md D-ENC-01); it does not need an ongoing executable regression here.
    /// </summary>
    internal static class EncodingOracle
    {
#if NET10_0_OR_GREATER
        [ModuleInitializer]
        internal static void RegisterCodePagesProvider()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
#endif

        /// <summary>
        /// Returns the BCL's own <see cref="Encoding"/> for <paramref name="codePage"/>, configured
        /// with strict replacement fallbacks in both directions so its behavior is directly
        /// comparable to <see cref="DbfTools.Encodings.SingleByteEncoding"/>'s fixed '?' (0x3F)
        /// encode fallback. Never use the single-argument <see cref="Encoding.GetEncoding(int)"/>
        /// overload as an oracle -- see the HARD RULES above.
        /// </summary>
        internal static Encoding Strict(int codePage)
        {
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
    }
}
