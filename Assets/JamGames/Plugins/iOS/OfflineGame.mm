#import <UIKit/UIKit.h>
#import <WebKit/WebKit.h>
#import "UnityInterface.h"

@interface DepremJamWebView : WKWebView <WKNavigationDelegate>
@property(nonatomic, copy) NSString *receiver;
@end

@implementation DepremJamWebView
- (void)closeWithMessage:(NSString *)message
{
    NSString *target = self.receiver;
    if (target == nil) return;
    self.receiver = nil;
    self.navigationDelegate = nil;
    [self stopLoading];
    [self removeFromSuperview];
    UnitySendMessage(target.UTF8String, "OnJamPageClosed", message.UTF8String);
}
- (void)webView:(WKWebView *)webView decidePolicyForNavigationAction:(WKNavigationAction *)action
    decisionHandler:(void (^)(WKNavigationActionPolicy))decide
{
    NSURL *url = action.request.URL;
    if ([url.scheme isEqualToString:@"deprem-jam"] && [url.host isEqualToString:@"close"]) {
        decide(WKNavigationActionPolicyCancel);
        [self closeWithMessage:@""];
        return;
    }
    BOOL local = [url.scheme isEqualToString:@"about"] || [url.host isEqualToString:@"jam.deprem.invalid"];
    decide(local ? WKNavigationActionPolicyAllow : WKNavigationActionPolicyCancel);
}
- (void)webViewWebContentProcessDidTerminate:(WKWebView *)webView
{
    [self closeWithMessage:@"Oyun penceresi kapandı. Oyunu yeniden açabilirsin."];
}
- (void)webView:(WKWebView *)webView didFailProvisionalNavigation:(WKNavigation *)navigation withError:(NSError *)error
{
    if (error.code != NSURLErrorCancelled) [self closeWithMessage:@"Oyun sayfası yüklenemedi."];
}
@end

extern "C" void DepremOpenJamPage(const char *receiver, const char *html)
{
    NSString *target = [NSString stringWithUTF8String:receiver];
    NSString *page = [NSString stringWithUTF8String:html];
    dispatch_async(dispatch_get_main_queue(), ^{
        UIView *parent = UnityGetGLViewController().view;
        if (!parent.window) {
            UnitySendMessage(target.UTF8String, "OnJamPageClosed", "Oyun penceresi açılamadı.");
            return;
        }
        DepremJamWebView *web = [[DepremJamWebView alloc] initWithFrame:CGRectZero configuration:[WKWebViewConfiguration new]];
        web.receiver = target;
        web.navigationDelegate = web;
        web.opaque = YES;
        web.backgroundColor = UIColor.blackColor;
        web.scrollView.bounces = NO;
        web.scrollView.scrollEnabled = NO;
        web.scrollView.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;
        web.translatesAutoresizingMaskIntoConstraints = NO;
        [parent addSubview:web];
        [NSLayoutConstraint activateConstraints:@[
            [web.leadingAnchor constraintEqualToAnchor:parent.leadingAnchor],
            [web.trailingAnchor constraintEqualToAnchor:parent.trailingAnchor],
            [web.topAnchor constraintEqualToAnchor:parent.topAnchor],
            [web.bottomAnchor constraintEqualToAnchor:parent.bottomAnchor]
        ]];
        [web loadHTMLString:page baseURL:[NSURL URLWithString:@"https://jam.deprem.invalid/"]];
    });
}
