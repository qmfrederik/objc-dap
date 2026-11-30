using System.Buffers.Binary;
using System.ComponentModel;

namespace Objc.Dap.Runtime
{
    public partial class Objc2Runtime
    {
        // NSException (gnustep-base 1.31, Headers/Foundation/NSException.h):
        // Instance variable   Type
        // _e_name             NSString *
        // _e_reason           NSString *
        // _reserved           void *      // private: the user info and the call stack
        // The instance variables are found by name in the class metadata (see GetInstanceVariables), so their offsets
        // are not hardcoded. The name and the reason are all a debugger needs to explain an exception.
        private const string ExceptionClassName = "NSException";
        private const string ExceptionNameInstanceVariable = "_e_name";
        private const string ExceptionReasonInstanceVariable = "_e_reason";

        // On Windows, objc_exception_throw raises an SEH exception the way MSVC raises C++ exceptions (libobjc2
        // eh_win32_msvc.cc, https://github.com/gnustep/libobjc2/blob/master/eh_win32_msvc.cc). It lives in its
        // frame as an EXCEPTION_RECORD (winnt.h), 64-bit layout:
        // Offset   Field                     Value
        // 0        ExceptionCode             0xE06D7363 (EH_EXCEPTION_NUMBER, 'msc' | 0xE0000000)
        // 4        ExceptionFlags
        // 8        ExceptionRecord
        // 16       ExceptionAddress
        // 24       NumberParameters          4
        // 32       ExceptionInformation[0]   0x19930520 (EH_MAGIC_NUMBER1)
        // 40       ExceptionInformation[1]   id *: the argument of objc_exception_throw, which holds the thrown object
        // 48       ExceptionInformation[2]   _MSVC_ThrowInfo *
        // 56       ExceptionInformation[3]   the base of the image-relative addresses in the throw info
        // Windows copies the record as it dispatches it, and the copies point to the same object.
        private const uint MsvcExceptionCode = 0xE06D7363;
        private const ulong MsvcMagicNumber = 0x19930520;
        private const int ExceptionRecordNumberParametersOffset = 24;
        private const int ExceptionRecordInformationOffset = 32;
        private const int ExceptionRecordMatchSize = ExceptionRecordInformationOffset + (2 * sizeof(ulong));

        // The part of the stack searched for the exception record, counting from the caller of objc_exception_throw.
        private const int MaxExceptionSearchBytes = 16 * 1024;

        // The range of addresses which can point to an object on 64-bit platforms, to skip what is not a pointer.
        private const ulong MinUserAddress = 0x10000;
        private const ulong MaxUserAddress = 0x0000_FFFF_FFFF_FFFF;

        /// <summary>
        /// Gets a value indicating whether <paramref name="object"/> is an <c>NSException</c>, or an instance of a subclass.
        /// </summary>
        public bool IsException(Objc2Object @object)
        {
            ArgumentNullException.ThrowIfNull(@object);

            if (@object == Objc2Object.Null || @object.IsSmallObject)
            {
                return false;
            }

            try
            {
                // A pointer to the NSException class is not an exception: its isa is the metaclass, which has the same name.
                if (this.IsMetaClass(@object.Isa))
                {
                    return false;
                }

                nuint current = @object.Isa;

                for (int depth = 0; current != 0 && depth < MaxClassChainDepth; depth++)
                {
                    var @class = this.ReadClass(current);

                    if (@class == Objc2Class.Null)
                    {
                        return false;
                    }

                    if (this.GetClassName(@class) == ExceptionClassName)
                    {
                        return true;
                    }

                    current = @class.SuperClass;
                }
            }
            catch (Win32Exception)
            {
            }
            catch (InvalidOperationException)
            {
            }

            return false;
        }

        /// <summary>
        /// Reads the name and the reason of an <c>NSException</c>.
        /// </summary>
        /// <returns>
        /// <see langword="null"/> if <paramref name="object"/> is not an exception, or its instance variables can't be read.
        /// </returns>
        public Objc2ExceptionInfo? TryReadException(Objc2Object @object)
        {
            ArgumentNullException.ThrowIfNull(@object);

            if (!this.IsException(@object))
            {
                return null;
            }

            var className = this.GetClassName(@object);

            if (className == null)
            {
                return null;
            }

            try
            {
                var instanceVariables = this.GetInstanceVariables(@object);

                return new Objc2ExceptionInfo()
                {
                    ClassName = className,
                    Name = this.ReadExceptionString(@object, instanceVariables, ExceptionNameInstanceVariable),
                    Reason = this.ReadExceptionString(@object, instanceVariables, ExceptionReasonInstanceVariable),
                };
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        private string? ReadExceptionString(Objc2Object exception, IReadOnlyList<Objc2InstanceVariable> instanceVariables, string name)
        {
            var instanceVariable = instanceVariables.FirstOrDefault(v => v.Name == name);

            if (instanceVariable == null)
            {
                return null;
            }

            try
            {
                return this.GetInstanceVariableValue(exception, instanceVariable) is Objc2Object value && value != Objc2Object.Null
                    ? this.GetStringValue(value)
                    : null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// Finds the object thrown by <c>objc_exception_throw</c>, from the exception it raises.
        /// </summary>
        /// <remarks>
        /// <para>
        /// When nothing catches the exception, the debugger is told about it while it is being raised, when the argument
        /// of <c>objc_exception_throw</c> is no longer in a register. On Windows, the exception record is still on the
        /// stack though, and points to where <c>objc_exception_throw</c> keeps the thrown object. This is how libobjc2
        /// finds the object itself, in <c>_objc_unhandled_exception_filter</c>.
        /// </para>
        /// <para>
        /// On Linux, there is no exception record: the debugger is only told about the exception once the process
        /// aborts, after libobjc2 freed what it raised. The debug adapter reads the thrown object from the registers of
        /// <c>objc_exception_throw</c> instead, and checks it with <see cref="TryReadExceptionObject"/>.
        /// </para>
        /// </remarks>
        /// <param name="start">The lowest address to search, usually the stack pointer of the innermost frame.</param>
        /// <param name="end">The address past the range, usually the stack pointer of the caller of <c>objc_exception_throw</c>.</param>
        /// <param name="thrown">The thrown object, which is not necessarily an <c>NSException</c>.</param>
        public bool TryFindThrownObject(nuint start, nuint end, out Objc2Object thrown)
        {
            thrown = Objc2Object.Null;

            if (start == 0 || end <= start)
            {
                return false;
            }

            var length = (int)Math.Min((ulong)(end - start), MaxExceptionSearchBytes) & ~(IntPtr.Size - 1);
            var stack = new byte[length];

            try
            {
                this.processMemoryReader.ReadExactly(end - (nuint)length, stack);
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
                return false;
            }

            return this.TryFindMsvcThrownObject(stack, out thrown);
        }

        // The MSVC exception record, which is how libobjc2 raises exceptions on Windows.
        private bool TryFindMsvcThrownObject(ReadOnlySpan<byte> stack, out Objc2Object thrown)
        {
            thrown = Objc2Object.Null;

            try
            {
                // From the caller of objc_exception_throw downwards, as its record is the first one raised.
                for (int offset = (stack.Length - ExceptionRecordMatchSize) & ~(IntPtr.Size - 1); offset >= 0; offset -= IntPtr.Size)
                {
                    var record = stack.Slice(offset, ExceptionRecordMatchSize);

                    if (BinaryPrimitives.ReadUInt32LittleEndian(record) != MsvcExceptionCode
                        || BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(ExceptionRecordNumberParametersOffset)) < 2
                        || BinaryPrimitives.ReadUInt64LittleEndian(record.Slice(ExceptionRecordInformationOffset)) != MsvcMagicNumber)
                    {
                        continue;
                    }

                    var objectAddress = BinaryPrimitives.ReadUInt64LittleEndian(record.Slice(ExceptionRecordInformationOffset + sizeof(ulong)));
                    var @object = objectAddress == 0 ? 0 : this.processMemoryReader.ReadUInt64LittleEndian((nuint)objectAddress);

                    if (@object != 0)
                    {
                        thrown = this.ReadObject((nuint)@object);
                        return thrown != Objc2Object.Null;
                    }
                }
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
            }

            return false;
        }

        /// <summary>
        /// Reads the <c>NSException</c> at <paramref name="address"/>, if there is one there.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="ReadObject"/>, this does not log when the address does not hold an object, which is expected
        /// when probing for the exception.
        /// </remarks>
        /// <returns><see langword="null"/> if <paramref name="address"/> is not an <c>NSException</c>.</returns>
        public Objc2Object? TryReadExceptionObject(nuint address)
        {
            if (address < MinUserAddress || address > MaxUserAddress || !this.processMemoryReader.IsAligned(address))
            {
                return null;
            }

            try
            {
                if (!this.processMemoryReader.IsDereferencableMemory(address))
                {
                    return null;
                }

                var isa = (nuint)this.processMemoryReader.ReadUInt64LittleEndian(address);

                if (isa == 0 || !this.processMemoryReader.IsAligned(isa) || !this.ValidateClassHierarchy(isa))
                {
                    return null;
                }

                var @object = new Objc2Object() { Address = address, Isa = isa };
                return this.IsException(@object) ? @object : null;
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
                return null;
            }
        }
    }
}
