using System.Text;
using DbfTools.Encodings;
using DbfTools.Structs;

namespace DbfTools
{
    public partial class DbfReader
    {
        /// <summary>
        /// Resolves the <see cref="Encoding"/> a 'C' field should be decoded with, for one file.
        /// Precedence (ENC-02): an explicit caller-supplied encoding always wins; otherwise the
        /// header's language-driver byte (<see cref="DbfHeader.language"/>) selects a shipped
        /// codepage when it names one; otherwise cp1252 is the fallback.
        /// </summary>
        /// <remarks>
        /// This is the single shared resolution expression for both reader paths (ENC-08), extracted
        /// for the same reason <see cref="DbfPrologue"/>'s own remarks give for extracting the
        /// prologue read: it lives here exactly once so a rule added to one reader's 'C' arm cannot be
        /// forgotten in the other's. Called once per file by each reader, before its record loop, so
        /// both paths resolve identically for the same file.
        /// </remarks>
        /// <param name="caller">
        /// The encoding the caller explicitly supplied, or <see langword="null"/> if the caller
        /// expressed no preference (D-14-05). This is distinct from the null the public two-argument
        /// overload rejects -- that overload never forwards a null this deep; it throws
        /// <see cref="ArgumentNullException"/> before this method is ever reached.
        /// </param>
        /// <param name="header">The file's already-parsed, already-validated header.</param>
        internal static Encoding ResolveCharEncoding(Encoding? caller, DbfHeader header)
        {
            return caller ?? LanguageDriverMap.Resolve(header.language);
        }
    }
}
