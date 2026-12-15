#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <AppTrackingTransparency/AppTrackingTransparency.h>

typedef void (*UnityServiceATTCallback)(int status);

// 0 notDetermined, 1 restricted, 2 denied, 3 authorized (ATTrackingManagerAuthorizationStatus).
extern "C" int UnityService_ATTStatus()
{
    if (@available(iOS 14, *)) return (int)[ATTrackingManager trackingAuthorizationStatus];
    return 3; // before iOS 14 tracking is allowed
}

static void UnityService_DoRequestATT(UnityServiceATTCallback cb)
{
    if (@available(iOS 14, *)) {
        [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {
            dispatch_async(dispatch_get_main_queue(), ^{ cb((int)status); });
        }];
    } else {
        cb(3);
    }
}

// iOS ignores the request (returns notDetermined, no prompt) unless the app is active, e.g. right at launch.
extern "C" void UnityService_RequestATT(UnityServiceATTCallback cb)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        if ([UIApplication sharedApplication].applicationState == UIApplicationStateActive) {
            UnityService_DoRequestATT(cb);
            return;
        }
        __block id observer = [[NSNotificationCenter defaultCenter]
            addObserverForName:UIApplicationDidBecomeActiveNotification object:nil queue:[NSOperationQueue mainQueue]
            usingBlock:^(NSNotification *note) {
                [[NSNotificationCenter defaultCenter] removeObserver:observer];
                UnityService_DoRequestATT(cb);
            }];
    });
}
