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
                var propertyName = field.fieldName;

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