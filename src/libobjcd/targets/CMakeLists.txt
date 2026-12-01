add_executable(target target.m)
# Per-target options come after CMAKE_C_FLAGS_<CONFIG>, so -O0 overrides the config's -O level.
target_compile_options(target PRIVATE -O0)
target_link_libraries(target PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadVariables SimpleTarget_CanReadVariables.m)
target_compile_options(SimpleTarget_CanReadVariables PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadVariables PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanExpandSet SimpleTarget_CanExpandSet.m)
target_compile_options(SimpleTarget_CanExpandSet PRIVATE -O0)
target_link_libraries(SimpleTarget_CanExpandSet PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadData SimpleTarget_CanReadData.m)
target_compile_options(SimpleTarget_CanReadData PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadData PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadClass SimpleTarget_CanReadClass.m)
target_compile_options(SimpleTarget_CanReadClass PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadClass PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadEmptyCollections SimpleTarget_CanReadEmptyCollections.m)
target_compile_options(SimpleTarget_CanReadEmptyCollections PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadEmptyCollections PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadUninitializedVariables SimpleTarget_CanReadUninitializedVariables.m)
target_compile_options(SimpleTarget_CanReadUninitializedVariables PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadUninitializedVariables PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadNestedInstanceVariables SimpleTarget_CanReadNestedInstanceVariables.m)
target_compile_options(SimpleTarget_CanReadNestedInstanceVariables PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadNestedInstanceVariables PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_CanReadInstanceVariables SimpleTarget_CanReadInstanceVariables.m)
target_compile_options(SimpleTarget_CanReadInstanceVariables PRIVATE -O0)
target_link_libraries(SimpleTarget_CanReadInstanceVariables PRIVATE gnustep::gnustep)

add_executable(SimpleTarget_ThrowsException SimpleTarget_ThrowsException.m)
target_compile_options(SimpleTarget_ThrowsException PRIVATE -O0)
target_link_libraries(SimpleTarget_ThrowsException PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadStrings ObjcRuntime_CanReadStrings.m)
target_compile_options(ObjcRuntime_CanReadStrings PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadStrings PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadNumbers ObjcRuntime_CanReadNumbers.m)
target_compile_options(ObjcRuntime_CanReadNumbers PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadNumbers PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadBaseTypes ObjcRuntime_CanReadBaseTypes.m)
target_compile_options(ObjcRuntime_CanReadBaseTypes PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadBaseTypes PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadArray ObjcRuntime_CanReadArray.m)
target_compile_options(ObjcRuntime_CanReadArray PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadArray PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadDictionary ObjcRuntime_CanReadDictionary.m)
target_compile_options(ObjcRuntime_CanReadDictionary PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadDictionary PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadSet ObjcRuntime_CanReadSet.m)
target_compile_options(ObjcRuntime_CanReadSet PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadSet PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadData ObjcRuntime_CanReadData.m)
target_compile_options(ObjcRuntime_CanReadData PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadData PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadClass ObjcRuntime_CanReadClass.m)
target_compile_options(ObjcRuntime_CanReadClass PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadClass PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadInstanceVariables ObjcRuntime_CanReadInstanceVariables.m)
target_compile_options(ObjcRuntime_CanReadInstanceVariables PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadInstanceVariables PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanReadException ObjcRuntime_CanReadException.m)
target_compile_options(ObjcRuntime_CanReadException PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanReadException PRIVATE gnustep::gnustep)

add_executable(ObjcRuntime_CanFindThrownObject ObjcRuntime_CanFindThrownObject.m)
target_compile_options(ObjcRuntime_CanFindThrownObject PRIVATE -O0)
target_link_libraries(ObjcRuntime_CanFindThrownObject PRIVATE gnustep::gnustep)

# Copy required DLLs to the build directory on Windows after building the target executable.
if(WIN32)
    add_custom_command(TARGET target POST_BUILD
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${gnustep-base_BIN_DIRS_RELEASE}/gnustep-base-1_31.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libffi_BIN_DIRS_RELEASE}/libffi.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libxslt_BIN_DIRS_RELEASE}/libxslt.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libxml2_BIN_DIRS_RELEASE}/libxml2.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libiconv_BIN_DIRS_RELEASE}/iconv-2.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libcurl_BIN_DIRS_RELEASE}/libcurl.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${openssl_BIN_DIRS_RELEASE}/libcrypto-3-x64.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${openssl_BIN_DIRS_RELEASE}/libssl-3-x64.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${zlib_BIN_DIRS_RELEASE}/zlib1.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libobjc2_BIN_DIRS_RELEASE}/objc.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libdispatch_BIN_DIRS_RELEASE}/dispatch.dll" "${CMAKE_CURRENT_BINARY_DIR}/"
        COMMAND "${CMAKE_COMMAND}" -E copy_if_different "${libdispatch_BIN_DIRS_RELEASE}/blocksRuntime.dll" "${CMAKE_CURRENT_BINARY_DIR}/")
endif(WIN32)
