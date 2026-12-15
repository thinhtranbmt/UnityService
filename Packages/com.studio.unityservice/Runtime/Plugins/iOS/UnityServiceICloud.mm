#import <Foundation/Foundation.h>
#include <string.h>
#include <stdlib.h>

static NSString* const kUnityServiceKey = @"unityservice_save";

extern "C" bool UnityService_ICloudAvailable()
{
    return [[NSFileManager defaultManager] ubiquityIdentityToken] != nil;
}

// Returned buffer is freed by the Mono/IL2CPP marshaller.
extern "C" char* UnityService_ICloudLoad()
{
    NSUbiquitousKeyValueStore* store = [NSUbiquitousKeyValueStore defaultStore];
    [store synchronize];
    NSString* value = [store stringForKey:kUnityServiceKey];
    if (value == nil) return NULL;
    const char* utf8 = [value UTF8String];
    char* copy = (char*)malloc(strlen(utf8) + 1);
    strcpy(copy, utf8);
    return copy;
}

extern "C" bool UnityService_ICloudSave(const char* value)
{
    if (value == NULL) return false;
    NSUbiquitousKeyValueStore* store = [NSUbiquitousKeyValueStore defaultStore];
    [store setString:[NSString stringWithUTF8String:value] forKey:kUnityServiceKey];
    return [store synchronize];
}
