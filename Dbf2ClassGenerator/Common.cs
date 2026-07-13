using DbfTools.Structs;
using System.Text;
using DbfTools;

namespace Dbf2ClassGenerator
{
    internal class Common
    {
        public static string GenerateCSharpClass(DbfFieldReader dbfReader, List<FieldDescriptor> fieldDescriptors, string className)
        {
            var sb = new StringBuilder();
            sb.AppendLine("using System;");
            sb.AppendLine();
            sb.AppendLine($"public class {className}");
            sb.AppendLine("{");
            foreach (FieldDescriptor field in fieldDescriptors)
            {
                string? cSharpType = MapDbTypeToCSharpType(field.fieldType, field.count, field.fieldName, dbfReader);
                string? propertyName = ToSafeIdentifier(field.fieldName);

                if (propertyName == null)
                {
                    // The column name cannot be expressed as a C# identifier (WR-09). We deliberately
                    // do NOT rewrite it into something legal: DbfReader maps columns to properties BY
                    // NAME via reflection, so a property named anything other than the column's actual
                    // name would never be populated -- we would be trading a compile error for silent
                    // data loss. Skipping the column is the honest outcome, and it matches how an
                    // undecodable column type is handled just below.
                    sb.AppendLine($"    // Column '{Sanitize(field.fieldName)}' cannot be expressed as a C# identifier and is not mapped.");
                    continue;
                }

                if (cSharpType == null)
                {
                    // The reader cannot decode this column's type byte. Emitting a property for it
                    // would DECLARE it -- and DbfReader.ReadDbf<T>()'s throwing default: arm fires
                    // precisely when a column has an undecodable type byte AND a property is declared
                    // for it, so the generated class would be unreadable by the very reader it exists
                    // to feed (CR-04). Leaving the column undeclared is the supported contract: the
                    // reader reads and discards its bytes and the record cursor stays aligned.
                    sb.AppendLine($"    // Column '{propertyName}' (type '{field.fieldType}') is not supported by DbfTools and is intentionally not mapped.");
                    continue;
                }

                sb.AppendLine($"    public {cSharpType} {propertyName} {{ get; set; }}");
            }

            sb.AppendLine("}");
            return sb.ToString();
        }

        /// <summary>
        /// C# keywords that are legal DBF column names. Escaping these with a leading '@' keeps the
        /// source compilable while leaving the identifier's actual NAME unchanged -- which is what
        /// preserves DbfReader's reflection-by-name mapping.
        /// </summary>
        private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
        {
            "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
            "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
            "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
            "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
            "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
            "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
            "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
            "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
            "void", "volatile", "while"
        };

        /// <summary>
        /// Returns <paramref name="raw"/> as a C# identifier safe to emit into generated source, or
        /// <c>null</c> when it cannot be one.
        /// </summary>
        /// <remarks>
        /// SECURITY (WR-09): <paramref name="raw"/> is 11 raw bytes straight out of an UNTRUSTED file.
        /// Nothing previously validated that it was a legal C# identifier before interpolating it into
        /// source the developer is about to compile and run. A column name containing '}' and ';' --
        /// both of which fit inside 11 bytes -- closes the class body early and lands the remaining
        /// bytes at namespace scope. Untrusted input flowing into generated code is a code-injection
        /// shape even when the blast radius is one developer's machine.
        ///
        /// NOTE the deliberate non-fix: an illegal name is REJECTED, not rewritten. DbfReader maps
        /// columns to properties BY NAME via reflection, so renaming "2ND_QTR" to "_2ND_QTR" would
        /// produce a property the reader never populates -- trading a loud compile error for silent
        /// data loss. A KEYWORD is the one case that can be escaped safely, because '@class' is an
        /// identifier whose name is still "class", so reflection still finds it.
        /// </remarks>
        private static string? ToSafeIdentifier(string raw)
        {
            // The fieldName is a fixed-width, NUL-padded field; trim the padding before validating.
            string name = (raw ?? string.Empty).Trim().Trim('\0');

            if (name.Length == 0)
            {
                return null;
            }

            foreach (char c in name)
            {
                // Deliberately stricter than the C# spec (which permits Unicode letters and
                // connector/formatting characters): DBF column names are ASCII by this library's own
                // documented encoding assumption, so anything outside [A-Za-z0-9_] is not a name we
                // should be emitting into source.
                bool isAsciiLetterOrDigit =
                    (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');

                if (!isAsciiLetterOrDigit && c != '_')
                {
                    return null;
                }
            }

            if (char.IsDigit(name[0]))
            {
                // A leading digit cannot be escaped away without RENAMING the column, which would break
                // the reflection mapping. Reject.
                return null;
            }

            return CSharpKeywords.Contains(name) ? "@" + name : name;
        }

        /// <summary>
        /// Renders an untrusted column name safe to place inside a generated single-line '//' comment.
        /// </summary>
        /// <remarks>
        /// Allow-list, not deny-list: everything outside [A-Za-z0-9_ .-] becomes '?'. That covers the
        /// obvious comment-escapes (CR and LF, which would end the '//' comment and drop the remaining
        /// bytes into executable source) and also strips braces and semicolons, which have no business
        /// in a comment and whose absence keeps the generated file's braces trivially balanced.
        /// </remarks>
        private static string Sanitize(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c in (raw ?? string.Empty).Trim().Trim('\0'))
            {
                bool allowed =
                    (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
                    c == '_' || c == ' ' || c == '.' || c == '-';

                sb.Append(allowed ? c : '?');
            }

            return sb.ToString();
        }

        /// <summary>
        /// Maps a DBF field type byte to the C# type the generated property should have, or
        /// <c>null</c> when DbfTools cannot decode the type at all -- meaning NO property should be
        /// emitted for that column.
        /// </summary>
        /// <remarks>
        /// The set of types handled here must stay in lockstep with DbfReader's field-type switch. A
        /// type the reader supports but this method does not would generate a property that silently
        /// never receives a value; a type the reader does NOT support but this method emits a property
        /// for would make ReadDbf&lt;T&gt;() throw DbfFormatException(UnsupportedFieldType) on the
        /// generated class. Both break the generate-then-read round trip, which is the generator's
        /// entire reason to exist.
        /// </remarks>
        private static string? MapDbTypeToCSharpType(char dbType, byte decimalCount, string fieldName, DbfFieldReader dbfReader)
        {
            switch (dbType)
            {
                case 'N': // Number
                    if (decimalCount > 0) return "decimal";  // if the field has decimal places, we'll use decimal

                    if (dbfReader.MaxValues.ContainsKey(fieldName) && dbfReader.MinValues.ContainsKey(fieldName)) // we're checking if the field has min/max info
                    {
                        long maxValue = dbfReader.MaxValues[fieldName];
                        long minValue = dbfReader.MinValues[fieldName];

                        if (minValue >= int.MinValue && maxValue <= int.MaxValue)  // if the values are within the int range, we'll use int
                        {
                            return "int";
                        }

                        return "long";  // otherwise we'll use long
                    }
                    return "int"; // Default to int if we don't have min/max info
                case 'C': return "string";
                case 'D': return "DateTime";
                case 'T': return "DateTime";  // the reader DOES support 'T' -- mapping it to `object` lost the value silently
                case 'L': return "bool";
                case 'F': return "double";

                // NOT "object". See the remarks above: a declared property for an undecodable column
                // is exactly the condition that makes the reader throw.
                default: return null;
            }
        }
    }
}