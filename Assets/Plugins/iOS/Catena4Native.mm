#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();

extern "C" void C4_ShareText(const char* text)
{
    NSString* s = [NSString stringWithUTF8String:text];
    UIActivityViewController* vc = [[UIActivityViewController alloc] initWithActivityItems:@[s] applicationActivities:nil];
    UIViewController* root = UnityGetGLViewController();
    // su iPad il foglio e' un popover e vuole un punto di ancoraggio
    vc.popoverPresentationController.sourceView = root.view;
    vc.popoverPresentationController.sourceRect = CGRectMake(root.view.bounds.size.width / 2, root.view.bounds.size.height / 2, 1, 1);
    [root presentViewController:vc animated:YES completion:nil];
}

extern "C" void C4_Haptic(int strength)
{
    UIImpactFeedbackStyle style = strength == 0 ? UIImpactFeedbackStyleLight : strength == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy;
    UIImpactFeedbackGenerator* g = [[UIImpactFeedbackGenerator alloc] initWithStyle:style];
    [g impactOccurred];
}
