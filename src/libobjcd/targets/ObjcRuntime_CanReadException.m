#include <Foundation/Foundation.h>
#include "common.h"

int main()
{
    NSException *exception = [NSException exceptionWithName:@"MyException" reason:@"Something went wrong" userInfo:nil];
    NSException *noReason = [NSException exceptionWithName:@"NoReasonException" reason:nil userInfo:nil];
    NSArray *notAnException = @[@"item"];
    Class exceptionClass = [NSException class];

    // Unbuffered so output appears immediately when stdout is a pipe.
    setvbuf(stdout, NULL, _IONBF, 0);

    PRINT_ADDRESS(exception);
    PRINT_ADDRESS(noReason);
    PRINT_ADDRESS(notAnException);
    PRINT_ADDRESS(exceptionClass);
    printf("---\n");

    getchar();
}
