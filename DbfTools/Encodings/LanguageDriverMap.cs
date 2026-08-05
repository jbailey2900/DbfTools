using System.Text;

namespace DbfTools.Encodings
{
    /// <summary>
    /// Maps a dBASE/Visual FoxPro language-driver ID (byte 29 of a DBF header,
    /// <c>DbfHeader.language</c>) to the codepage number the published sources assign it, and
    /// resolves that ID to one of this library's shipped <see cref="Encoding"/> instances.
    /// <see cref="Resolve"/> is a total function over <see cref="byte"/>: every one of the 256
    /// possible values returns a non-null <see cref="Encoding"/> reference-equal to one of exactly
    /// three shipped instances, never throws, and never calls a runtime codepage-lookup API.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Sources (both fetched and cross-checked 2026-08-05; see <c>13-RESEARCH.md</c> "Language-driver
    /// ID -&gt; codepage map"):
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// GDAL's <c>GetEncodingFromLDIDNumber()</c>, in <c>ogr/ogrsf_frmts/shape/ogrshapelayer.cpp</c>,
    /// https://github.com/OSGeo/gdal -- a production geospatial library (MIT licensed, part of the
    /// widely-deployed GDAL/OGR shapefile reader) with the most complete published table found.
    /// </description></item>
    /// <item><description>
    /// Microsoft Knowledge Base article Q129631, "Understanding Code Pages in Visual FoxPro",
    /// https://jeffpar.github.io/kbarchive/kb/129/Q129631/ (archived Microsoft KB).
    /// </description></item>
    /// </list>
    /// <para>
    /// Every ID both sources cover agrees exactly -- no discrepancies were found between the two,
    /// which is why the overlapping rows below are marked "well-attested". Rows found only in the
    /// GDAL table are marked "single-sourced (GDAL)".
    /// </para>
    /// <para>
    /// A third source claims <c>0x03</c> maps to codepage 1251. That claim was checked against both
    /// sources above, which agree exactly that <c>0x03</c> maps to 1252, and is rejected here as a
    /// transcription error rather than treated as a valid third data point. Do not "fix" the
    /// <c>0x03</c> row based on that source.
    /// </para>
    /// <para>
    /// <b><c>0x57</c> is deliberately absent from the table below</b> (D-13-13, decided during
    /// planning). GDAL's table names <c>0x57</c> ISO-8859-1 (the dBASE default ANSI driver,
    /// "LDID/87"), not literally cp1252, and this library ships no ISO-8859-1 table. ISO-8859-1 and
    /// cp1252 agree on <c>0x00-0x7F</c> and <c>0xA0-0xFF</c> but diverge on <c>0x80-0x9F</c>, where
    /// cp1252 has printable punctuation and ISO-8859-1 has C1 control codes. Runtime behaviour is
    /// identical either way, because cp1252 IS the fallback (see <see cref="Resolve"/>) -- the only
    /// thing at stake is what a permanent, cited comment asserts as fact, and writing
    /// "<c>0x57</c> -&gt; cp1252 per GDAL" would attribute to that source a claim it does not make.
    /// The ROADMAP's own Phase 13 deliverable list shows <c>0x57</c> -&gt; 1252; this is a deliberate,
    /// recorded divergence from that wording (D-13-06), not an omission.
    /// </para>
    /// <para>
    /// This file never calls the BCL's codepage-lookup factory, in any form, guarded or not, to
    /// resolve a language-driver ID. net48's BCL has cp852 natively while net10.0's does not without
    /// a registered provider, so such a call would decode the same 852-tagged file to different
    /// characters on different runtimes -- a fresh instance of the silent-divergence defect class
    /// this milestone exists to eliminate. Determinism is the deliverable (D-13-04). This file also
    /// contains no exception-handling construct: <see cref="Resolve"/>'s non-throwing guarantee
    /// (ENC-06) is met by never reaching a throwing path, not by catching one.
    /// </para>
    /// </remarks>
    internal static class LanguageDriverMap
    {
        /// <summary>
        /// Returns the codepage number the published sources assign to <paramref name="languageDriverId"/>,
        /// or <see langword="null"/> if no published source assigns one (including the unset value
        /// <c>0x00</c> and the deliberately-unmapped <c>0x57</c>; see the type-level remarks).
        /// </summary>
        /// <param name="languageDriverId">The raw language-driver ID byte (DBF header byte 29).</param>
        internal static int? ToCodePage(byte languageDriverId)
        {
            switch (languageDriverId)
            {
                // Well-attested: both GDAL and MS KB Q129631 agree exactly.
                case 0x01: return 437;
                case 0x02: return 850;
                case 0x03: return 1252; // see type remarks: a third source's 0x03->1251 claim is rejected

                // Single-sourced (GDAL only) from here down, unless noted otherwise.
                case 0x04: return 10000; // Standard Macintosh
                case 0x08: return 865;
                case 0x0A: return 850;
                case 0x0B: return 437;
                case 0x0D: return 437;
                case 0x0E: return 850;
                case 0x0F: return 437;
                case 0x10: return 850;
                case 0x11: return 437;
                case 0x12: return 850;
                case 0x13: return 932; // Japanese Shift-JIS
                case 0x14: return 850;
                case 0x15: return 437;
                case 0x16: return 850;
                case 0x17: return 865;
                case 0x18: return 437;
                case 0x19: return 437;
                case 0x1A: return 850;
                case 0x1B: return 437;
                case 0x1C: return 863; // French Canadian
                case 0x1D: return 850;
                case 0x1F: return 852;
                case 0x22: return 852;
                case 0x23: return 852;
                case 0x24: return 860; // Portuguese
                case 0x25: return 850;
                case 0x26: return 866;
                case 0x37: return 850;
                case 0x40: return 852;
                case 0x4D: return 936; // Simplified Chinese GBK
                case 0x4E: return 949; // Korean
                case 0x4F: return 950; // Traditional Chinese Big5
                case 0x50: return 874; // Thai

                // 0x57 is deliberately absent here -- see the type-level remarks (D-13-13). It falls
                // through to the default arm below like any other unmapped ID.

                case 0x58: return 1252; // single-sourced (GDAL)
                case 0x59: return 1252; // single-sourced (GDAL)

                // Well-attested: both GDAL and MS KB Q129631 agree exactly.
                case 0x64: return 852;
                case 0x65: return 866;
                case 0x66: return 865;
                case 0x67: return 861;
                case 0x68: return 895;
                case 0x69: return 620; // Mazovia/Polish
                case 0x6A: return 737; // Greek MS-DOS
                case 0x6B: return 857; // Turkish

                // Single-sourced (GDAL only) from here down, unless noted otherwise.
                case 0x6C: return 863;
                case 0x78: return 950;
                case 0x79: return 949;
                case 0x7A: return 936;
                case 0x7B: return 932;
                case 0x7C: return 874;
                case 0x86: return 737;
                case 0x87: return 852;
                case 0x88: return 857;

                // Well-attested: both GDAL and MS KB Q129631 agree exactly.
                case 0x96: return 10007; // Russian Macintosh
                case 0x97: return 10029; // Macintosh EE
                case 0x98: return 10006; // Greek Macintosh -- single-sourced (MS KB only; not present in the fetched GDAL excerpt)
                case 0xC8: return 1250; // Eastern European Windows
                case 0xC9: return 1251; // Russian Windows
                case 0xCA: return 1254; // Turkish Windows
                case 0xCB: return 1253; // Greek Windows

                // Single-sourced (GDAL only).
                case 0xCC: return 1257; // Baltic Windows

                // 0x00 (unset) and every ID not assigned by either published source, including 0x57
                // (deliberately unmapped, see type remarks) fall through here.
                default: return null;
            }
        }

        /// <summary>
        /// Resolves <paramref name="languageDriverId"/> to one of this library's three shipped,
        /// verified <see cref="Encoding"/> instances. Every input, including <c>0x00</c> and any ID
        /// naming a codepage this library does not ship, resolves to a non-null instance -- this
        /// method never throws and never returns <see langword="null"/>.
        /// </summary>
        /// <param name="languageDriverId">The raw language-driver ID byte (DBF header byte 29).</param>
        internal static Encoding Resolve(byte languageDriverId)
        {
            int? codePage = ToCodePage(languageDriverId);

            if (codePage == 437)
            {
                return DbfEncodings.Cp437;
            }

            if (codePage == 850)
            {
                return DbfEncodings.Cp850;
            }

            // Every other value -- including 1252 itself, null (unmapped, e.g. 0x00 and 0x57), and
            // any ID naming a codepage this library does not ship (e.g. 0x64->852, 0xC8->1250) --
            // falls back to cp1252 here. This default arm is the whole of the D-13-04 fallback: plain
            // data-driven control flow with no exception path to guard.
            return DbfEncodings.Cp1252;
        }
    }
}
