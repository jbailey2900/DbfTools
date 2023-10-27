using DbfTools.Structs;
using System.Collections;
using System.Text;
using DbfTools;

namespace Dbf2ClassGenerator
{
    internal class Common
    {
        public static string GenerateCSharpClass(DbfFieldReader dbfReader, ArrayList fieldDescriptors, string className)
        {
            var sb = new StringBuilder();
            sb.AppendLine("using System;");
            sb.AppendLine();
            sb.AppendLine($"public class {className}");
            sb.AppendLine("{");
            foreach (FieldDescriptor field in fieldDescriptors)
            {
                var cSharpType = MapDbTypeToCSharpType(field.fieldType, field.count, field.fieldName, dbfReader);
                var propertyName = field.fieldName;
                sb.AppendLine($"    public {cSharpType} {propertyName} {{ get; set; }}");
            }

            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string MapDbTypeToCSharpType(char dbType, byte decimalCount, string fieldName, DbfFieldReader dbfReader)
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
                case 'L': return "bool";
                case 'F': return "double";
                default: return "object";
            }
        }
    }
}