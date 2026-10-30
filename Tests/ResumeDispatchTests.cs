using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class ResumeDispatchTests
{
    public static void Run()
    {
        var cache = new ResumeDispatchCache(); var token = Guid.NewGuid(); var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        var digest = new byte[32]; var body = new byte[] { 1, 2, 3 }; int grants = 0;
        byte[] Grant() { grants++; return body; }
        var first = cache.Resolve(token, world, epoch, 7, "Take", digest, Grant);
        Check(grants == 1 && first.SequenceEqual(body), "First dispatch issues one original grant.");
        first[0] = 99; body[0] = 88;
        Check(cache.Resolve(token, world, epoch, 7, "Take", digest, Grant).SequenceEqual(new byte[] { 1, 2, 3 }) && grants == 1,
            "Lost response retry returns immutable original bytes without another grant.");
        Check(cache.Resolve(token, world, epoch, 8, "Take", digest, Grant) == null && grants == 1, "Token cannot switch request id.");
        Check(cache.Resolve(token, world, epoch, 7, "Store", digest, Grant) == null, "Token cannot switch operation.");
        Check(cache.Resolve(token, Guid.NewGuid(), epoch, 7, "Take", digest, Grant) == null, "Token cannot switch world.");
        digest[0] = 5;
        Check(cache.Resolve(token, world, epoch, 7, "Take", digest, Grant) == null, "Changed source proof cannot borrow a dispatch.");
        var freshConnection = new ResumeDispatchCache();
        Check(freshConnection.Resolve(token, world, epoch, 7, "Take", new byte[32], () => null).Length == 0,
            "A different connection has no cached delivery authority.");
        int attempts = 0; var failure = new ResumeDispatchCache(); var failedToken = Guid.NewGuid();
        Reject<IOException>(() => failure.Resolve(failedToken, world, epoch, 7, "Take", new byte[32], () => { attempts++; throw new IOException("grant uncertain"); }), "Uncertain grant failure cannot be silently retried.");
        Check(failure.Resolve(failedToken, world, epoch, 7, "Take", new byte[32], () => { attempts++; return new byte[] { 9 }; }).Length == 0 && attempts == 1,
            "Grant callback failure stays retired on same-token retries.");
        var bounded = new ResumeDispatchCache(); int callbacks = 0;
        for (int i = 0; i < 16; i++) bounded.Resolve(Guid.NewGuid(), world, epoch, i + 1, "Store", new byte[32], () => { callbacks++; return new byte[16384]; });
        Check(bounded.Resolve(Guid.NewGuid(), world, epoch, 17, "Store", new byte[32], () => { callbacks++; return new byte[] { 1 }; }) == null && callbacks == 16,
            "Dispatch cache cap refuses BEFORE a seventeenth grant callback.");
        Check(new ResumeDispatchCache().Resolve(Guid.NewGuid(), world, epoch, 7, "Take", new byte[32], () => new byte[16385]).Length == 0,
            "Oversized replies never enter dispatch cache.");
    }
}
