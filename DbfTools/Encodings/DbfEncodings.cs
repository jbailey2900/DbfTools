using DbfTools.Encodings;
using System.Text;

// Root namespace is deliberate: a consumer already writing "using DbfTools;" to reach DbfReader
// gets the escape hatch with no second using directive, which is what makes a future
// DbfReader.ReadDbf<T>(path, DbfEncodings.Cp437)-shaped overload read naturally.
namespace DbfTools
{
    /// <summary>
    /// The permanent, public set of built-in codepage <see cref="Encoding"/> instances this library
    /// ships. No provider registration (<see cref="Encoding.RegisterProvider"/>) and no package
    /// reference are required to use any member of this class -- each instance is a self-contained,
    /// BCL-only <see cref="Encoding"/> subclass built from a hand-committed lookup table.
    /// </summary>
    /// <remarks>
    /// Each field's declared type is <see cref="Encoding"/>, not the concrete internal
    /// implementation type, deliberately: the set of codepages committed here is permanent (this
    /// class's public surface ships on the public NuGet gallery), but the implementation behind each
    /// instance is free to change in a later release without breaking a consumer who only ever binds
    /// to <see cref="Encoding"/>.
    ///
    /// Every instance's <see cref="Encoding.EncoderFallback"/> and
    /// <see cref="Encoding.DecoderFallback"/> properties are settable but inert -- an unmappable char
    /// always encodes to <c>0x3F</c> ('?'), matching what .NET's own codepage encoders emit. Setting
    /// either property has no effect on this instance's behavior.
    /// </remarks>
    public static class DbfEncodings
    {
        /// <summary>
        /// Windows-1252 ("Western European (Windows)", codepage 1252). Decodes and encodes the full
        /// 0x00-0xFF byte range with no provider registration and no package reference required, on
        /// both .NET Framework 4.8 and modern .NET.
        /// </summary>
        public static readonly Encoding Cp1252 =
            new SingleByteEncoding(CodePageTables.Cp1252Table, 1252, "windows-1252", "Western European (Windows)");

        /// <summary>
        /// IBM/OEM codepage 437 ("OEM United States", codepage 437) -- the original DOS OEM codepage
        /// and a common dBASE-era encoding. Decodes and encodes the full 0x00-0xFF byte range with no
        /// provider registration and no package reference required, on both .NET Framework 4.8 and
        /// modern .NET.
        /// </summary>
        public static readonly Encoding Cp437 =
            new SingleByteEncoding(CodePageTables.Cp437Table, 437, "ibm437", "OEM United States");

        /// <summary>
        /// IBM/OEM codepage 850 ("Western European (DOS)", codepage 850) -- the Western-European DOS
        /// codepage and a common dBASE-era encoding. Decodes and encodes the full 0x00-0xFF byte range
        /// with no provider registration and no package reference required, on both .NET Framework 4.8
        /// and modern .NET.
        /// </summary>
        public static readonly Encoding Cp850 =
            new SingleByteEncoding(CodePageTables.Cp850Table, 850, "ibm850", "Western European (DOS)");
    }
}
