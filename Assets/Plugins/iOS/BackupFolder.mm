#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>

#if !__has_feature(objc_arc)
#error "BackupFolder.mm 은 -fobjc-arc 로 컴파일해야 합니다 (BackupFolder.mm.meta 의 CompileFlags)."
#endif

extern "C" UIViewController *UnityGetGLViewController(void);
extern "C" void UnitySendMessage(const char *obj, const char *method, const char *msg);

// 사용자가 '파일' 앱 화면에서 고른 폴더 안의 백업 폴더를 읽고 쓴다. 앱 밖의 폴더라서 앱을 지워도 남는다.
// 폴더는 북마크(base64)로 기억한다. 앱을 지우면 북마크도 사라지므로 다시 깔면 폴더를 다시 고른다.
// iCloud Drive 폴더도 고를 수 있으므로 모든 읽기/쓰기는 NSFileCoordinator를 거친다 (아직 안 받은 파일은 받아 온다).

static NSString *Str(const char *s) { return s ? [NSString stringWithUTF8String:s] : @""; }

// C#으로 돌려주는 문자열은 IL2CPP가 free 한다.
static char *Out(NSString *s) { return s ? strdup(s.UTF8String) : NULL; }

static NSString *Describe(NSError *error) { return error ? error.description : @"알 수 없는 오류"; }

static NSURL *Resolve(NSString *bookmark, BOOL *stale)
{
    NSData *data = [[NSData alloc] initWithBase64EncodedString:bookmark options:0];
    if (!data) return nil;
    return [NSURL URLByResolvingBookmarkData:data options:NSURLBookmarkResolutionWithoutUI
                               relativeToURL:nil bookmarkDataIsStale:stale error:nil];
}

static NSString *MakeBookmark(NSURL *url, NSError **error)
{
    return [[url bookmarkDataWithOptions:0 includingResourceValuesForKeys:nil relativeToURL:nil error:error]
            base64EncodedStringWithOptions:0];
}

static BOOL IsFolder(NSURL *url)
{
    BOOL isDir = NO;
    return [NSFileManager.defaultManager fileExistsAtPath:url.path isDirectory:&isDir] && isDir;
}

/// 폴더를 지워도 북마크는 '최근 삭제된 항목' 안의 폴더를 계속 가리킨다. 거기에 백업하면 곧 사라진다.
static BOOL InTrash(NSURL *url) { return [url.pathComponents containsObject:@".Trash"]; }

// ---------------- 백업 폴더 ----------------

@interface PIBackupFolder : NSObject
@end

@implementation PIBackupFolder
{
    NSURL *_root;
    NSURL *_base;
    BOOL _accessing;
    UIBackgroundTaskIdentifier _task;
}

- (instancetype)initWithBookmark:(NSString *)bookmark name:(NSString *)name create:(BOOL)create
{
    if (!(self = [super init])) return nil;
    _task = UIBackgroundTaskInvalid;
    BOOL stale = NO;
    _root = Resolve(bookmark, &stale);
    if (!_root) return nil;
    _accessing = [_root startAccessingSecurityScopedResource];
    if (!_accessing || !IsFolder(_root) || InTrash(_root)) { [self close]; return nil; }

    // 다시 설치한 뒤 백업 폴더 자체를 고른 경우 (한글 이름은 자모가 풀려 있을 수 있어 합쳐서 비교)
    BOOL isBase = [_root.lastPathComponent.precomposedStringWithCanonicalMapping
                   isEqualToString:name.precomposedStringWithCanonicalMapping];
    _base = isBase ? _root : [_root URLByAppendingPathComponent:name isDirectory:YES];
    if (create && [self makeFolder:_base]) { [self close]; return nil; }

    // 앱을 나가는 순간 시작한 백업도 끝낼 시간을 얻는다.
    __weak PIBackupFolder *weakSelf = self;
    _task = [UIApplication.sharedApplication beginBackgroundTaskWithName:@"Backup" expirationHandler:^{ [weakSelf endTask]; }];
    return self;
}

- (void)endTask
{
    @synchronized (self)
    {
        if (_task == UIBackgroundTaskInvalid) return;
        [UIApplication.sharedApplication endBackgroundTask:_task];
        _task = UIBackgroundTaskInvalid;
    }
}

- (void)close
{
    if (_accessing) [_root stopAccessingSecurityScopedResource];
    _accessing = NO;
    [self endTask];
}

- (BOOL)exists { return IsFolder(_base); }

- (NSURL *)folder:(NSString *)dir { return dir.length ? [_base URLByAppendingPathComponent:dir isDirectory:YES] : _base; }

- (NSURL *)file:(NSString *)name in:(NSString *)dir { return [[self folder:dir] URLByAppendingPathComponent:name isDirectory:NO]; }

/// 성공하면 nil, 실패하면 오류 설명 (아래 함수들도 같다).
- (NSString *)makeFolder:(NSURL *)url
{
    if (IsFolder(url)) return nil;
    __block NSString *failure = nil;
    NSError *error = nil;
    [[[NSFileCoordinator alloc] initWithFilePresenter:nil] coordinateWritingItemAtURL:url options:0 error:&error byAccessor:^(NSURL *u) {
        NSError *e = nil;
        if (![NSFileManager.defaultManager createDirectoryAtURL:u withIntermediateDirectories:YES attributes:nil error:&e]) failure = Describe(e);
    }];
    return error ? Describe(error) : failure;
}

/// 한 줄에 "크기\t이름".
- (NSString *)list:(NSString *)dir into:(NSMutableString *)lines
{
    NSURL *folder = [self folder:dir];
    if (!IsFolder(folder)) return nil;
    __block NSString *failure = nil;
    NSError *error = nil;
    [[[NSFileCoordinator alloc] initWithFilePresenter:nil] coordinateReadingItemAtURL:folder options:0 error:&error byAccessor:^(NSURL *u) {
        NSError *e = nil;
        NSArray<NSURL *> *items = [NSFileManager.defaultManager contentsOfDirectoryAtURL:u includingPropertiesForKeys:nil options:0 error:&e];
        if (!items) { failure = Describe(e); return; }
        for (NSURL *item in items)
        {
            NSString *name = item.lastPathComponent;
            NSURL *real = item;
            // iCloud에만 있고 아직 받지 않은 파일은 ".이름.icloud" 로 보일 수 있다.
            if ([name hasPrefix:@"."] && [name hasSuffix:@".icloud"] && name.length > 8)
            {
                name = [name substringWithRange:NSMakeRange(1, name.length - 8)];
                real = [u URLByAppendingPathComponent:name isDirectory:NO];
            }
            NSNumber *isDir = nil, *size = nil;
            [real getPromisedItemResourceValue:&isDir forKey:NSURLIsDirectoryKey error:nil];
            if (isDir.boolValue) continue;
            [real getPromisedItemResourceValue:&size forKey:NSURLFileSizeKey error:nil];
            // 크기를 모르면 -1 → 다음 백업 때 다시 복사한다.
            [lines appendFormat:@"%lld\t%@\n", size ? size.longLongValue : -1LL, name];
        }
    }];
    return error ? Describe(error) : failure;
}

- (NSString *)write:(NSString *)name in:(NSString *)dir from:(NSString *)source
{
    NSString *made = [self makeFolder:[self folder:dir]];
    if (made) return made;
    NSError *error = nil;
    NSData *data = [NSData dataWithContentsOfFile:source options:NSDataReadingMappedIfSafe error:&error];
    if (!data) return Describe(error);
    __block NSString *failure = nil;
    error = nil;
    [[[NSFileCoordinator alloc] initWithFilePresenter:nil] coordinateWritingItemAtURL:[self file:name in:dir]
        options:NSFileCoordinatorWritingForReplacing error:&error byAccessor:^(NSURL *u) {
        NSError *e = nil;
        if (![data writeToURL:u options:0 error:&e]) failure = Describe(e);
    }];
    return error ? Describe(error) : failure;
}

- (NSString *)read:(NSString *)name in:(NSString *)dir to:(NSString *)target
{
    __block NSString *failure = nil;
    NSError *error = nil;
    [[[NSFileCoordinator alloc] initWithFilePresenter:nil] coordinateReadingItemAtURL:[self file:name in:dir] options:0 error:&error byAccessor:^(NSURL *u) {
        NSError *e = nil;
        NSData *data = [NSData dataWithContentsOfURL:u options:NSDataReadingMappedIfSafe error:&e];
        if (!data || ![data writeToFile:target options:0 error:&e]) failure = Describe(e);
    }];
    return error ? Describe(error) : failure;
}

- (NSString *)remove:(NSString *)name in:(NSString *)dir
{
    __block NSString *failure = nil;
    NSError *error = nil;
    [[[NSFileCoordinator alloc] initWithFilePresenter:nil] coordinateWritingItemAtURL:[self file:name in:dir]
        options:NSFileCoordinatorWritingForDeleting error:&error byAccessor:^(NSURL *u) {
        NSError *e = nil;
        if (![NSFileManager.defaultManager removeItemAtURL:u error:&e] && e.code != NSFileNoSuchFileError) failure = Describe(e);
    }];
    return error ? Describe(error) : failure;
}

@end

// ---------------- 폴더 고르기 ----------------

@interface PIBackupPicker : NSObject <UIDocumentPickerDelegate>
@property (nonatomic, copy) NSString *object;
@property (nonatomic, copy) NSString *method;
@end

static PIBackupPicker *s_Picker; // 화면이 떠 있는 동안 붙잡아 둔다 (delegate는 weak)

@implementation PIBackupPicker

- (void)send:(NSString *)result
{
    UnitySendMessage(self.object.UTF8String, self.method.UTF8String, result.UTF8String);
    if (s_Picker == self) s_Picker = nil;
}

- (void)documentPicker:(UIDocumentPickerViewController *)controller didPickDocumentsAtURLs:(NSArray<NSURL *> *)urls
{
    NSURL *url = urls.firstObject;
    if (!url) { [self send:@"cancel"]; return; }
    BOOL accessing = [url startAccessingSecurityScopedResource];
    NSError *error = nil;
    NSString *bookmark = MakeBookmark(url, &error);
    if (accessing) [url stopAccessingSecurityScopedResource];
    if (!bookmark) NSLog(@"[Backup] 폴더를 기억할 수 없음: %@", error);
    [self send:bookmark ? [@"ok|" stringByAppendingString:bookmark] : @"error"];
}

- (void)documentPickerWasCancelled:(UIDocumentPickerViewController *)controller { [self send:@"cancel"]; }

@end

// ---------------- C# 에서 부르는 함수 (IosBackupFolder) ----------------

extern "C"
{
    /// 결과는 "ok|<북마크>", "cancel", "error" 로 Unity에 보낸다.
    void _PIBackup_Pick(const char *object, const char *method)
    {
        PIBackupPicker *picker = [PIBackupPicker new];
        picker.object = Str(object);
        picker.method = Str(method);
        s_Picker = picker;
        UIDocumentPickerViewController *vc = [[UIDocumentPickerViewController alloc] initForOpeningContentTypes:@[ UTTypeFolder ]];
        vc.delegate = picker;
        vc.allowsMultipleSelection = NO;
        [UnityGetGLViewController() presentViewController:vc animated:YES completion:nil];
    }

    int _PIBackup_HasAccess(const char *bookmark)
    {
        BOOL stale = NO;
        NSURL *url = Resolve(Str(bookmark), &stale);
        if (!url || ![url startAccessingSecurityScopedResource]) return 0;
        BOOL ok = IsFolder(url) && !InTrash(url);
        [url stopAccessingSecurityScopedResource];
        return ok ? 1 : 0;
    }

    /// 북마크가 낡았으면(폴더를 옮기거나 이름을 바꾼 경우 등) 새 북마크, 그대로 써도 되면 NULL.
    char *_PIBackup_Renew(const char *bookmark)
    {
        BOOL stale = NO;
        NSURL *url = Resolve(Str(bookmark), &stale);
        if (!url || !stale || ![url startAccessingSecurityScopedResource]) return NULL;
        NSString *renewed = MakeBookmark(url, nil);
        [url stopAccessingSecurityScopedResource];
        return Out(renewed);
    }

    /// 열 수 없으면 NULL. 다 쓰면 _PIBackup_Close.
    void *_PIBackup_Open(const char *bookmark, const char *name, int create)
    {
        @autoreleasepool
        {
            return (__bridge_retained void *)[[PIBackupFolder alloc] initWithBookmark:Str(bookmark) name:Str(name) create:create != 0];
        }
    }

    void _PIBackup_Close(void *handle)
    {
        @autoreleasepool
        {
            PIBackupFolder *folder = (__bridge_transfer PIBackupFolder *)handle;
            [folder close];
        }
    }

    int _PIBackup_Exists(void *handle) { return [(__bridge PIBackupFolder *)handle exists] ? 1 : 0; }

    /// 성공하면 "K" + 목록, 실패하면 "E" + 오류 설명.
    char *_PIBackup_List(void *handle, const char *dir)
    {
        @autoreleasepool
        {
            NSMutableString *lines = [NSMutableString stringWithString:@"K"];
            NSString *failure = [(__bridge PIBackupFolder *)handle list:Str(dir) into:lines];
            return Out(failure ? [@"E" stringByAppendingString:failure] : lines);
        }
    }

    // 아래 셋은 성공하면 NULL, 실패하면 오류 설명.
    char *_PIBackup_Write(void *handle, const char *dir, const char *name, const char *source)
    {
        @autoreleasepool { return Out([(__bridge PIBackupFolder *)handle write:Str(name) in:Str(dir) from:Str(source)]); }
    }

    char *_PIBackup_Read(void *handle, const char *dir, const char *name, const char *target)
    {
        @autoreleasepool { return Out([(__bridge PIBackupFolder *)handle read:Str(name) in:Str(dir) to:Str(target)]); }
    }

    char *_PIBackup_Delete(void *handle, const char *dir, const char *name)
    {
        @autoreleasepool { return Out([(__bridge PIBackupFolder *)handle remove:Str(name) in:Str(dir)]); }
    }
}
