using System.Data;
using System.Reflection;
using System.Text;
using DbfTools;

namespace DbfToolsTests
{
    /// <summary>
    /// D-14-06 part 1: the fast PR-time guard against one specific named regression -- someone
    /// "simplifying" the two one-argument overloads (<see cref="DbfReader.ReadDbf{T}(string)"/>,
    /// <see cref="DbfReader.ReadDataTable(string)"/>) into a single method carrying an optional
    /// <c>Encoding</c> parameter with a default value. That change is source-compatible (every
    /// existing call site still compiles) and binary-incompatible (D-ENC-03): C# bakes an optional
    /// argument's default value into the CALLER's compiled IL at the call site, so an assembly
    /// already compiled against the one-argument signature -- Crossbow, compiled against
    /// <c>DbfTools 1.0.0</c> -- would throw <see cref="MissingMethodException"/> at load time
    /// against a library that collapsed the pair.
    /// </summary>
    /// <remarks>
    /// This test runs INSIDE the assembly it inspects, so it can see the method table but
    /// structurally cannot observe the CLR's actual cross-version bind behaviour,
    /// <c>AssemblyVersion</c> resolution, or a real <see cref="MissingMethodException"/>. That
    /// proof is D-14-06 part 2 -- the real link proof in the <c>net48-smoke</c> CI job, which
    /// substitutes this branch's freshly built <c>DbfTools.dll</c> into the pinned-<c>[1.0.0]</c>
    /// PackSmoke consumer and re-runs its already-compiled exe without recompiling. Nothing in
    /// this file may assert on <c>AssemblyVersion</c>, <c>FileVersion</c>, or any binding
    /// behaviour -- that would be false confidence.
    /// </remarks>
    [TestClass]
    public class BinaryCompatibilityTests
    {
        [TestMethod]
        public void ReadDbf_OneArgumentOverload_IsPhysicallyPresentWithNoOptionalParameter()
        {
            // ReadDbf<T> is generic, so an exact-types GetMethod fights the generic-method binder.
            // Filter by shape instead: the single public static ReadDbf member whose parameter
            // list has length 1 and whose sole parameter type is string.
            MethodInfo[] readDbfMethods = typeof(DbfReader)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "ReadDbf")
                .Where(m => m.GetParameters().Length == 1)
                .Where(m => m.GetParameters()[0].ParameterType == typeof(string))
                .ToArray();

            Assert.AreEqual(1, readDbfMethods.Length,
                "API-03: expected exactly one public static ReadDbf<T>(string) overload to be physically present in the built assembly.");

            ParameterInfo dbfFileParam = readDbfMethods[0].GetParameters()[0];
            Assert.IsFalse(dbfFileParam.IsOptional,
                "API-04: ReadDbf<T>(string)'s sole parameter must not report IsOptional -- an optional parameter here would mean the one-argument and two-argument overloads were collapsed into a single method with a default argument, which is binary-incompatible with an assembly compiled against 1.0.0.");
            Assert.IsFalse(dbfFileParam.HasDefaultValue,
                "API-04: ReadDbf<T>(string)'s sole parameter must not report HasDefaultValue -- same collapsed-overload regression as IsOptional above; both properties are independently settable and only the pair rules the collapse out.");
        }

        [TestMethod]
        public void ReadDataTable_OneArgumentOverload_IsPhysicallyPresentWithNoOptionalParameter()
        {
            // ReadDataTable is non-generic, so the exact-type GetMethod overload works directly.
            MethodInfo? readDataTable = typeof(DbfReader).GetMethod(
                "ReadDataTable",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);

            Assert.IsNotNull(readDataTable,
                "API-03: expected a public static ReadDataTable(string) overload to be physically present in the built assembly.");

            ParameterInfo dbfFileParam = readDataTable!.GetParameters()[0];
            Assert.IsFalse(dbfFileParam.IsOptional,
                "API-04: ReadDataTable(string)'s sole parameter must not report IsOptional -- an optional parameter here would mean the one-argument and two-argument overloads were collapsed into a single method with a default argument, which is binary-incompatible with an assembly compiled against 1.0.0.");
            Assert.IsFalse(dbfFileParam.HasDefaultValue,
                "API-04: ReadDataTable(string)'s sole parameter must not report HasDefaultValue -- same collapsed-overload regression as IsOptional above; both properties are independently settable and only the pair rules the collapse out.");
        }

        [TestMethod]
        public void ReadDbfAndReadDataTable_TwoArgumentOverloads_AreSeparateMethodsNotTheSameOneSeenTwice()
        {
            MethodInfo[] readDbfMethods = typeof(DbfReader)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "ReadDbf")
                .ToArray();

            Assert.AreEqual(2, readDbfMethods.Length,
                "API-03: expected exactly two public static ReadDbf members (the one-argument and two-argument overloads) -- a count of anything else means an overload was lost or duplicated.");

            int[] readDbfParamCounts = readDbfMethods.Select(m => m.GetParameters().Length).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 2 }, readDbfParamCounts,
                "API-03: the two ReadDbf overloads must have parameter counts 1 and 2 respectively -- this is what makes this a real overload-pair assertion rather than 'at least one of each exists'.");

            MethodInfo[] readDataTableMethods = typeof(DbfReader)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "ReadDataTable")
                .ToArray();

            Assert.AreEqual(2, readDataTableMethods.Length,
                "API-03: expected exactly two public static ReadDataTable members (the one-argument and two-argument overloads) -- a count of anything else means an overload was lost or duplicated.");

            int[] readDataTableParamCounts = readDataTableMethods.Select(m => m.GetParameters().Length).OrderBy(n => n).ToArray();
            CollectionAssert.AreEqual(new[] { 1, 2 }, readDataTableParamCounts,
                "API-03: the two ReadDataTable overloads must have parameter counts 1 and 2 respectively -- this is what makes this a real overload-pair assertion rather than 'at least one of each exists'.");
        }
    }
}
