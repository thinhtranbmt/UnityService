#import <Foundation/Foundation.h>
#import <AppTrackingTransparency/AppTrackingTransparency.h>

typedef void (*UnityServiceATTCallback)(int status);

extern "C" void UnityService_RequestATT(UnityServiceATTCallback cb)
{
    if (@available(iOS 14, *)) {
        [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {
            dispatch_async(dispatch_get_main_queue(), ^{ cb((int)status); });
        }];
    } else {
        cb(3); // before iOS 14 tracking is allowed
    }
}
