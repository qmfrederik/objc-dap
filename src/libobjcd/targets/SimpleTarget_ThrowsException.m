#include <Foundation/Foundation.h>
#include <string.h>

static void ThrowException(void)
{
    @throw [NSException exceptionWithName:@"MyException" reason:@"Something went wrong" userInfo:nil];
}

// Throws an exception which nothing catches, or one which is caught if the first argument is "caught".
int main(int argc, char **argv)
{
    if (argc > 1 && strcmp(argv[1], "caught") == 0)
    {
        @try
        {
            ThrowException();
        }
        @catch (NSException *exception)
        {
            return 0;
        }
    }

    ThrowException();
    return 0;
}
