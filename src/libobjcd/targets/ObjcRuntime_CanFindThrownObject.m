#include <Foundation/Foundation.h>
#include <objc/objc-exception.h>
#include <signal.h>
#include "common.h"

// The frame of main, which throws.
static void *throwFrame;

// Reports the part of the stack between here and the frame which threw, which is what a debugger searches for the
// thrown object when the process stops because of an uncaught exception, then waits.
static void StopHere(void)
{
    void *innermost = __builtin_frame_address(0);

    PRINT_ADDRESS(innermost);
    PRINT_ADDRESS(throwFrame);
    printf("---\n");

    getchar();
}

static void OnUncaughtException(id exception)
{
    StopHere();
}

static void OnAbort(int signal)
{
    StopHere();
}

// "handler" stops in the handler libobjc2 calls for an uncaught exception, "abort" in the SIGABRT it raises without one.
int main(int argc, char **argv)
{
    NSException *exception = [NSException exceptionWithName:@"MyException" reason:@"Something went wrong" userInfo:nil];

    // Unbuffered so output appears immediately when stdout is a pipe.
    setvbuf(stdout, NULL, _IONBF, 0);

    if (argc > 1 && strcmp(argv[1], "abort") == 0)
    {
        objc_setUncaughtExceptionHandler(NULL);
        signal(SIGABRT, OnAbort);
    }
    else
    {
        objc_setUncaughtExceptionHandler(OnUncaughtException);
    }

    PRINT_ADDRESS(exception);
    throwFrame = __builtin_frame_address(0);
    @throw exception;
}
