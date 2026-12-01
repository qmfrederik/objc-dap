using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Objc.Dap;
using Objc.Dap.Runtime;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;

namespace ObjcDap.Tests.Runtime
{
    public class Objc2RuntimeTests
    {
        [Fact]
        public void SimpleTarget_CanReadVariables()
        {
            Dictionary<string, string?> values = new Dictionary<string, string?>()
            {
                { "small_object", null },
                { "obj", "NSObject" },
                { "otherMemory", null },
                { "number", null },
                { "not_set", null },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(SimpleTarget_CanReadVariables)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(values[name], className);
                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadStrings()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "emptyString", null },
                { "tinyString", null },
                { "constantStringUTF7", "NSConstantString" },
                { "constantStringUnicode", "NSConstantString" },
                { "formattedString", "GSCInlineString" },
                { "mutableString", "GSMutableString" },
                { "wideMutableString", "GSMutableString" },
                { "bufferString", "GSCBufferString" },
                { "wideBufferString", "GSUnicodeBufferString" },
                { "wideInlineString", "GSUInlineString" },
                { "subString", "GSCSubString" },
                { "wideSubString", "GSUnicodeSubString" },
            };

            Dictionary<string, string?> values = new Dictionary<string, string?>()
            {
                { "emptyString", string.Empty },
                { "tinyString", "Hi!"},
                { "constantStringUTF7", "Hello, World!" },
                { "constantStringUnicode", "Fichier non trouvé" },
                { "formattedString", "Hello, World!" },
                { "mutableString", "You can change me" },
                { "wideMutableString", "Cost: 5 €" },
                { "bufferString", "Backed by a buffer" },
                { "wideBufferString", "Price: 5 €" },
                { "wideInlineString", "Total: 42 €" },
                { "subString", "quick brown fox" },
                { "wideSubString", "quick brown fox" },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadStrings)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                var value = Assert.IsType<string>(runtime.GetObjectValue(objcValue));
                Assert.Equal(values[name], value);
                values.Remove(name);

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadNumbers()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "smallInt", null },
                { "smallFloat", null },
                { "smallRepeatingDouble", null },
                { "smallExtendedDouble", null },
                { "boolNumber", "NSBoolNumber" },
                { "reusedInt", "NSIntNumber" },
                { "intNumber", "NSIntNumber" },
                { "longLongNumber", "NSLongLongNumber" },
                { "unsignedLongLongNumber", "NSUnsignedLongLongNumber" },
                { "doubleNumber", "NSDoubleNumber" },
            };

            Dictionary<string, object?> values = new Dictionary<string, object?>()
            {
                { "smallInt", 42 },
                { "smallFloat", 3.14f },
                { "smallRepeatingDouble", 1.0d },
                { "smallExtendedDouble", 3.14d },
                { "boolNumber", true },
                { "reusedInt", 5 },
                { "intNumber", 1234567890 },
                { "longLongNumber", 5000000000L },
                { "unsignedLongLongNumber", 18446744073709551615ul },
                { "doubleNumber", 2.718281828459045d },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadNumbers)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                var expectedValue = values[name]!;
                var value = runtime.GetObjectValue(objcValue);
                Assert.Equal(expectedValue, value);

                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadBaseTypes()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "date", null },
                { "url", "NSURL" },
                { "point", "GSPointValue" },
                { "size", "GSSizeValue" },
                { "rect", "GSRectValue" },
                { "range", "GSRangeValue" },
            };

            Dictionary<string, object?> values = new Dictionary<string, object?>()
            {
                { "date", new DateTimeOffset(2023, 11, 14, 22, 13, 20, TimeSpan.Zero) },
                { "url", new Uri("https://example.com/path?query=1") },
                { "point", new PointF(1.5f, 2.5f) },
                { "size", new SizeF(640f, 480f) },
                { "rect", new RectangleF(10f, 20f, 300f, 200f) },
                { "range", new System.Range(5, 15) },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadBaseTypes)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                var expectedValue = values[name]!;
                var value = runtime.GetObjectValue(objcValue);
                Assert.Equal(expectedValue, value);

                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadArray()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "emptyArray", "GSInlineArray" },
                { "stringArray", "GSInlineArray" },
                { "mutableArray", "GSMutableArray" },
            };

            Dictionary<string, object?[]> values = new Dictionary<string, object?[]>()
            {
                { "emptyArray", new object?[]{ } },
                { "stringArray",new object?[]{ "one", "two", "three" }},
                { "mutableArray", new object?[]{ "a", "b", "c", 42 } },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadArray)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                var expectedValue = values[name]!;
                var count = runtime.GetIndexedVariablesCount(objcValue);
                Assert.Equal(expectedValue.Length, count);

                for (int i = 0; i < count; i++)
                {
                    var nestedObject = runtime.GetIndexedVariable(objcValue, i);
                    var nestedValue = runtime.GetObjectValue(nestedObject);

                    Assert.Equal(expectedValue[i], nestedValue);
                }

                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadDictionary()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "emptyDictionary", "GSDictionary" },
                { "stringDictionary", "GSDictionary" },
                { "mutableDictionary", "GSMutableDictionary" },
            };

            Dictionary<string, Dictionary<string, object?>> values = new Dictionary<string, Dictionary<string, object?>>()
            {
                { "emptyDictionary", new Dictionary<string, object?>() },
                { "stringDictionary", new Dictionary<string, object?>() { { "one", "uno" }, { "two", "dos" }, { "three", "tres" } } },
                { "mutableDictionary", Enumerable.Range(0, 20).ToDictionary(i => $"key{i}", i => (object?)(i * 10)) },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadDictionary)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                var expectedValue = values[name];
                var count = runtime.GetNamedVariablesCount(objcValue);
                Assert.Equal(expectedValue.Count, count);

                for (int i = 0; i < count; i++)
                {
                    (var key, var nestedObject) = runtime.GetNamedVariable(objcValue, i);

                    Assert.Contains(key, expectedValue.Keys);
                    Assert.Equal(expectedValue[key], runtime.GetObjectValue(nestedObject));
                    expectedValue.Remove(key);
                }

                Assert.Empty(expectedValue);
                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadSet()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "emptySet", "GSSet" },
                { "stringSet", "GSSet" },
                { "mutableSet", "GSMutableSet" },
            };

            Dictionary<string, List<object?>> values = new Dictionary<string, List<object?>>()
            {
                { "emptySet", new List<object?>() },
                { "stringSet", new List<object?>() { "one", "two", "three" } },
                { "mutableSet", Enumerable.Range(0, 20).Select(i => (object?)(i * 10)).ToList() },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadSet)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                // Set members have no defined order.
                var expectedValue = values[name];
                var count = runtime.GetIndexedVariablesCount(objcValue);
                Assert.Equal(expectedValue.Count, count);

                for (int i = 0; i < count; i++)
                {
                    var nestedObject = runtime.GetIndexedVariable(objcValue, i);
                    Assert.True(expectedValue.Remove(runtime.GetObjectValue(nestedObject)));
                }

                Assert.Empty(expectedValue);
                Assert.Equal(-1, runtime.GetNamedVariablesCount(objcValue));
                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_CanReadData()
        {
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "emptyData", "NSDataStatic" },
                { "staticData", "NSDataStatic" },
                { "smallData", "NSDataMalloc" },
                { "exactPreviewData", "NSDataMalloc" },
                { "largeData", "NSDataMalloc" },
                { "mutableData", "NSMutableDataMalloc" },
                { "emptyMutableData", "NSMutableDataMalloc" },
            };

            Dictionary<string, object?> values = new Dictionary<string, object?>()
            {
                { "emptyData", "<0 bytes>" },
                { "staticData", "<4 bytes: cafebabe>" },
                { "smallData", "<3 bytes: 010203>" },
                { "exactPreviewData", "<16 bytes: 000102030405060708090a0b0c0d0e0f>" },
                { "largeData", "<100 bytes: 000102030405060708090a0b0c0d0e0f…>" },
                { "mutableData", "<5 bytes: 0001020304>" },
                { "emptyMutableData", "<0 bytes>" },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadData)))
            {
                string? className = null;

                var objcValue = runtime.ReadObject((nuint)address);

                if (objcValue != Objc2Object.Null && !objcValue.IsSmallObject)
                {
                    var objcClass = runtime.ReadClass(objcValue.Isa);
                    className = runtime.GetClassName(objcClass);
                }

                Assert.Equal(classNames[name], className);
                classNames.Remove(name);

                Assert.Equal(values[name], runtime.GetObjectValue(objcValue));
                values.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
            Assert.Empty(values);
        }

        [Fact]
        public void ObjcRuntime_NonData_HasNoDataValue()
        {
            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadArray)))
            {
                var objcValue = runtime.ReadObject((nuint)address);
                Assert.Null(runtime.GetDataValue(objcValue));
            }
        }

        [Fact]
        public void ObjcRuntime_CanReadClass()
        {
            // Null for pointers that are not a class.
            Dictionary<string, string?> classNames = new Dictionary<string, string?>()
            {
                { "objectClass", "NSObject" },
                { "stringClass", "NSString" },
                { "arrayClass", "GSMutableArray" },
                { "metaClass", "NSObject" },
                { "nilClass", null },
                { "object", null },
                { "otherMemory", null },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadClass)))
            {
                var found = runtime.TryReadClass((nuint)address, out var @class);
                Assert.Equal(classNames[name] != null, found);
                Assert.Equal(classNames[name], found ? runtime.GetClassName(@class) : null);
                classNames.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(classNames);
        }

        [Fact]
        public void ObjcRuntime_CanDescribeCollections()
        {
            // Item count, and whether the children are indexed or named.
            Dictionary<string, (string ClassName, int ItemCount, bool Indexed)> arrays = new()
            {
                { "emptyArray", ("GSInlineArray", 0, true) },
                { "stringArray", ("GSInlineArray", 3, true) },
                { "mutableArray", ("GSMutableArray", 4, true) },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines("ObjcRuntime_CanReadArray"))
            {
                var expected = arrays[name];
                var info = runtime.DescribeObject(runtime.ReadObject((nuint)address));

                Assert.Equal(expected.ClassName, info.ClassName);
                Assert.Null(info.Value);
                Assert.Null(info.DataBuffer);
                Assert.Equal(expected.ItemCount, info.ItemCount);
                Assert.Equal(expected.ItemCount, info.IndexedVariablesCount);
                Assert.Equal(-1, info.NamedVariablesCount);
                arrays.Remove(name);
            }

            Assert.Empty(arrays);

            Dictionary<string, (string ClassName, int ItemCount)> dictionaries = new()
            {
                { "emptyDictionary", ("GSDictionary", 0) },
                { "stringDictionary", ("GSDictionary", 3) },
                { "mutableDictionary", ("GSMutableDictionary", 20) },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines("ObjcRuntime_CanReadDictionary"))
            {
                var expected = dictionaries[name];
                var info = runtime.DescribeObject(runtime.ReadObject((nuint)address));

                Assert.Equal(expected.ClassName, info.ClassName);
                Assert.Null(info.Value);
                Assert.Equal(expected.ItemCount, info.ItemCount);
                Assert.Equal(-1, info.IndexedVariablesCount);
                Assert.Equal(expected.ItemCount, info.NamedVariablesCount);
                dictionaries.Remove(name);
            }

            Assert.Empty(dictionaries);
        }

        [Fact]
        public void ObjcRuntime_CanDescribeValuesAndInstanceVariables()
        {
            foreach ((var runtime, var name, var address) in this.ReadLines("ObjcRuntime_CanReadStrings"))
            {
                var info = runtime.DescribeObject(runtime.ReadObject((nuint)address));

                // Strings have a value, but are not collections.
                Assert.IsType<string>(info.Value);
                Assert.Equal(-1, info.ItemCount);
                Assert.Equal(-1, info.IndexedVariablesCount);

                if (name == "tinyString")
                {
                    // Small objects have no class metadata, and no instance variables.
                    Assert.Equal("NSString", info.ClassName);
                    Assert.Equal(-1, info.NamedVariablesCount);
                }
                else if (name == "formattedString")
                {
                    Assert.Equal("GSCInlineString", info.ClassName);
                    Assert.True(info.NamedVariablesCount > 0, "The instance variables are exposed as named children.");
                }
            }

            foreach ((var runtime, var name, var address) in this.ReadLines("ObjcRuntime_CanReadClass"))
            {
                if (name != "object")
                {
                    continue;
                }

                // A plain object has no value, and exposes its instance variables.
                var info = runtime.DescribeObject(runtime.ReadObject((nuint)address));
                Assert.Equal("NSObject", info.ClassName);
                Assert.Null(info.Value);
                Assert.Equal(-1, info.ItemCount);
                Assert.True(info.NamedVariablesCount > 0);
            }
        }

        [Fact]
        public void ObjcRuntime_CanDescribeDataBuffers()
        {
            foreach ((var runtime, var name, var address) in this.ReadLines("ObjcRuntime_CanReadData"))
            {
                var @object = runtime.ReadObject((nuint)address);
                var info = runtime.DescribeObject(@object);

                if (name is "emptyData" or "emptyMutableData")
                {
                    Assert.Null(info.DataBuffer);
                }
                else
                {
                    Assert.True(runtime.TryGetDataBuffer(@object, out var buffer, out _));
                    Assert.Equal(buffer, info.DataBuffer);
                }
            }
        }

        [Fact]
        public void ObjcRuntime_NonDictionary_HasNoNamedVariables()
        {
            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadArray)))
            {
                var objcValue = runtime.ReadObject((nuint)address);
                Assert.Equal(-1, runtime.GetNamedVariablesCount(objcValue));
            }
        }

        [Fact]
        public void ObjcRuntime_CanReadInstanceVariables()
        {
            // Offsets come from the runtime's own ivar_getOffset in the target.
            Dictionary<string, (string Encoding, uint Size)> expected = new Dictionary<string, (string Encoding, uint Size)>()
            {
                { "baseInt", ("i", 4) },
                { "derivedDouble", ("d", 8) },
                { "derivedString", ("@", 8) },
                { "derivedChar", ("c", 1) },
            };

            IReadOnlyList<Objc2InstanceVariable>? instanceVariables = null;

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadInstanceVariables)))
            {
                if (name == "derived")
                {
                    instanceVariables = runtime.GetInstanceVariables(runtime.ReadObject((nuint)address));
                    continue;
                }

                Assert.NotNull(instanceVariables);
                var instanceVariable = Assert.Single(instanceVariables, v => v.Name == name);

                Assert.Equal((int)address, instanceVariable.Offset);
                Assert.StartsWith(expected[name].Encoding, instanceVariable.TypeEncoding);
                Assert.Equal(expected[name].Size, instanceVariable.Size);
                expected.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(expected);

            // Superclass instance variables come first.
            var names = instanceVariables!.Select(v => v.Name).ToList();
            Assert.True(names.IndexOf("baseInt") < names.IndexOf("derivedDouble"));
        }

        [Fact]
        public void ObjcRuntime_CanReadInstanceVariableValues()
        {
            Dictionary<string, object?> expected = new Dictionary<string, object?>()
            {
                { "baseInt", 42 },
                { "derivedDouble", 3.5 },
                { "derivedString", "text" },
                { "derivedChar", (sbyte)'x' },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadInstanceVariables)))
            {
                if (name != "derived")
                {
                    continue;
                }

                var derived = runtime.ReadObject((nuint)address);

                foreach (var instanceVariable in runtime.GetInstanceVariables(derived))
                {
                    if (!expected.Remove(instanceVariable.Name, out var expectedValue))
                    {
                        continue;
                    }

                    var value = runtime.GetInstanceVariableValue(derived, instanceVariable);

                    if (value is Objc2Object child)
                    {
                        value = runtime.GetObjectValue(child);
                    }

                    Assert.Equal(expectedValue, value);
                }
            }

            // All expected values have been processed.
            Assert.Empty(expected);
        }

        [Fact]
        public void ObjcRuntime_CanReadException()
        {
            Dictionary<string, (string? Name, string? Reason)?> exceptions = new Dictionary<string, (string? Name, string? Reason)?>()
            {
                { "exception", ("MyException", "Something went wrong") },
                { "noReason", ("NoReasonException", null) },
                { "notAnException", null },
                // A pointer to the class shares its name with its metaclass, which is what it looks like it is an instance of.
                { "exceptionClass", null },
            };

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanReadException)))
            {
                var objcValue = runtime.ReadObject((nuint)address);
                var info = runtime.TryReadException(objcValue);
                var expected = exceptions[name];

                Assert.Equal(expected != null, runtime.IsException(objcValue));

                // Probing an address, e.g. the value of a register, gives the same answer.
                Assert.Equal(expected != null ? (nuint)address : null, runtime.TryReadExceptionObject((nuint)address)?.Address);
                Assert.Null(runtime.TryReadExceptionObject((nuint)address + 1));

                if (expected == null)
                {
                    Assert.Null(info);
                }
                else
                {
                    Assert.NotNull(info);
                    Assert.Equal("NSException", info.ClassName);
                    Assert.Equal(expected.Value.Name, info.Name);
                    Assert.Equal(expected.Value.Reason, info.Reason);
                }

                exceptions.Remove(name);
            }

            // All expected values have been processed.
            Assert.Empty(exceptions);
        }

        // On Linux, the exception is found from the registers of objc_exception_throw instead, which only a debugger can
        // recover; see SimpleTarget_ThrowsException_UnhandledExceptionIsDescribed.
        [WindowsFact]
        public void ObjcRuntime_CanFindThrownObject()
        {
            Dictionary<string, ulong> addresses = new Dictionary<string, ulong>();
            var found = false;

            foreach ((var runtime, var name, var address) in this.ReadLines(nameof(ObjcRuntime_CanFindThrownObject)))
            {
                addresses.Add(name, address);

                // The runtime can only read the process while the line it was created for is being processed.
                if (name != "throwFrame")
                {
                    continue;
                }

                Assert.True(runtime.TryFindThrownObject((nuint)addresses["innermost"], (nuint)addresses["throwFrame"], out var thrown));
                Assert.Equal(addresses["exception"], (ulong)thrown.Address);
                Assert.Equal("MyException", runtime.TryReadException(thrown)?.Name);

                // Nothing was thrown in the part of the stack which doesn't belong to the throw.
                Assert.False(runtime.TryFindThrownObject((nuint)addresses["throwFrame"], (nuint)addresses["throwFrame"] + 0x1000, out _));
                found = true;
            }

            Assert.True(found);
        }

        [Fact]
        public void ObjcRuntime_NullAndSmallObjects_AreNotExceptions()
        {
            var runtime = new Objc2Runtime(
                Mock.Of<ProcessMemoryReader>(),
                NullLogger<Objc2Runtime>.Instance);

            Assert.False(runtime.IsException(Objc2Object.Null));
            Assert.False(runtime.IsException(new Objc2Object() { Address = 0x3 }));
            Assert.Null(runtime.TryReadException(Objc2Object.Null));
            Assert.False(runtime.TryFindThrownObject(0, 0x1000, out _));
            Assert.Null(runtime.TryReadExceptionObject(0));
            Assert.Null(runtime.TryReadExceptionObject(0x5));
        }

        [Fact]
        public void ObjcRuntime_NullAndSmallObjects_HaveNoInstanceVariables()
        {
            var runtime = new Objc2Runtime(
                Mock.Of<ProcessMemoryReader>(),
                NullLogger<Objc2Runtime>.Instance);

            Assert.Empty(runtime.GetInstanceVariables(Objc2Object.Null));
            Assert.Empty(runtime.GetInstanceVariables(new Objc2Object() { Address = 0x3 }));
            Assert.Throws<ArgumentNullException>(() => runtime.GetInstanceVariables(null!));
        }

        private IEnumerable<(Objc2Runtime runtime, string variableName, ulong adddress)> ReadLines(string testName, params string[] arguments)
        {
            var psi = new ProcessStartInfo()
            {
                FileName = TestAssets.GetTargetPath(testName),
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
            };

            foreach (var argument in arguments)
            {
                psi.ArgumentList.Add(argument);
            }

            var process = Process.Start(psi);
            Assert.NotNull(process);

            while (true)
            {
                var line = process.StandardOutput.ReadLine();

                if (line == null)
                {
                    Assert.Fail("The target process exited prematurely.  This is usually because of a crash or a missing shared library.");
                }

                if (line == "---")
                {
                    break;
                }

                using (var reader = ProcessMemoryReader.Create())
                {
                    reader.Open(process.Id);

                    var runtime = new Objc2Runtime(
                        reader,
                        NullLogger<Objc2Runtime>.Instance);

                    var parts = line.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                    var name = parts[0];
                    var address = ulong.Parse(parts[1].AsSpan(2), NumberStyles.HexNumber);

                    yield return (runtime, name, address);
                }
            }
        }
    }
}
