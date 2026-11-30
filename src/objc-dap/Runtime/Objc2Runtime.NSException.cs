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

        // On Linux, objc_exception_throw allocates an objc_exception (libobjc2 eh_personality.c,
        // https://github.com/gnustep/libobjc2/blob/master/eh_personality.c), and passes its _Unwind_Exception header,
        // which is described by the Itanium C++ ABI (https://itanium-cxx-abi.github.io/cxx-abi/abi-eh.html), to the unwinder.
        // Offset   Field                     Value
        // 0        handlerSwitchValue        int, followed by the cached landing pad, the next exception and catch_count
        // 32       unwindHeader              _Unwind_Exception, aligned to 16 bytes
        // 32       .exception_class          "GNUCOBJC", i.e. EXCEPTION_CLASS('G','N','U','C','O','B','J','C')
        // 40       .exception_cleanup
        // 48       .private_1
        // 56       .private_2
        // 64       object                    id: the argument of objc_exception_throw, right after the 32 bytes of the header
        private const ulong ItaniumExceptionClass = 0x474E55434F424A43;
        private const ulong ObjcExceptionHeaderOffset = 32;
        private const uint UnwindExceptionSize = 32;

        // The range of addresses which can point to the exception on 64-bit platforms, to skip what is not a pointer.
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
        /// On Linux, <c>objc_exception_throw</c> hands the unwinder an <c>objc_exception</c> (see
        /// <see cref="TryFindItaniumThrownObject"/>), which the frames of the unwinder keep pointers to. It is freed, but
        /// not overwritten, once the unwinder gives up, so it is found as well if the process stops after that, e.g. on
        /// the <c>SIGABRT</c> raised for an uncaught exception.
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

            return this.TryFindMsvcThrownObject(stack, out thrown)
                || this.TryFindItaniumThrownObject(stack, out thrown);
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
        /// Finds the <c>objc_exception</c> which libobjc2 raises on Linux, by looking for pointers to it.
        /// </summary>
        /// <remarks>
        /// The unwinder keeps pointers to the <c>_Unwind_Exception</c> header, and <c>objc_exception_throw</c> to the
        /// <c>objc_exception</c> it allocated, which is what it frees if nothing catches the exception. The header is
        /// recognized by its exception class, and is followed by the thrown object.
        /// </remarks>
        private bool TryFindItaniumThrownObject(ReadOnlySpan<byte> stack, out Objc2Object thrown)
        {
            thrown = Objc2Object.Null;

            var seen = new HashSet<ulong>();

            // From the caller of objc_exception_throw downwards, to be consistent with the other platforms.
            for (int offset = stack.Length - IntPtr.Size; offset >= 0; offset -= IntPtr.Size)
            {
                var candidate = BinaryPrimitives.ReadUInt64LittleEndian(stack.Slice(offset));

                // Most of the stack isn't a pointer, and reading memory which isn't mapped is expensive.
                if (candidate < MinUserAddress || candidate > MaxUserAddress || !this.processMemoryReader.IsAligned(candidate) || !seen.Add(candidate))
                {
                    continue;
                }

                var @object = this.TryReadThrownObjectAddress(candidate) ?? this.TryReadThrownObjectAddress(candidate + ObjcExceptionHeaderOffset);

                if (@object is ulong address)
                {
                    thrown = this.ReadObject((nuint)address);
                    return thrown != Objc2Object.Null;
                }
            }

            return false;
        }

        // Reads the thrown object from the _Unwind_Exception header at the address, if there is one.
        private ulong? TryReadThrownObjectAddress(ulong header)
        {
            try
            {
                if (this.processMemoryReader.ReadUInt64LittleEndian((nuint)header) != ItaniumExceptionClass)
                {
                    return null;
                }

                var @object = this.processMemoryReader.ReadUInt64LittleEndian((nuint)header + UnwindExceptionSize);
                return @object == 0 ? null : @object;
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
                return null;
            }
        }
    }
}
