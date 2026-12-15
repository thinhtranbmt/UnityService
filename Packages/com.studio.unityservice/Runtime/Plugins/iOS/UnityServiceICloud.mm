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

typedef void (*UnityServiceICloudChanged)(void);
static id gUnityServiceObserver = nil;

// Fires when iCloud delivers values from the server (incl. the initial sync on a new device).
extern "C" void UnityService_ICloudObserve(UnityServiceICloudChanged cb)
{
    if (gUnityServiceObserver != nil) return;
    gUnityServiceObserver = [[NSNotificationCenter defaultCenter]
        addObserverForName:NSUbiquitousKeyValueStoreDidChangeExternallyNotification
                    object:[NSUbiquitousKeyValueStore defaultStore]
                     queue:[NSOperationQueue mainQueue]
                usingBlock:^(NSNotification* note) { cb(); }];
    [[NSUbiquitousKeyValueStore defaultStore] synchronize];
}
