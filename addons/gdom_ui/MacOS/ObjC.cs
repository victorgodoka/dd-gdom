using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Gdom.MacOS;

/// <summary>
/// A rectangle in AppKit points, laid out like <c>CGRect</c>.
/// </summary>
/// <param name="X">Left edge.</param>
/// <param name="Y">Bottom edge.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CGRect(double X, double Y, double Width, double Height);

/// <summary>
/// Minimal bindings to the Objective-C runtime, enough to create and drive WebKit objects from C#.
/// </summary>
/// <remarks>
/// <c>objc_msgSend</c> is called through unmanaged function pointers cast to the exact prototype of each
/// message, as required on arm64. Objects returned by <c>alloc</c>/<c>new</c>/<c>copy</c> are owned by the
/// caller and must be passed to <see cref="Release"/>; everything else is autoreleased.
/// </remarks>
[SupportedOSPlatform("macos")]
internal static unsafe class ObjC
{
    /// <summary>
    /// The Objective-C runtime library.
    /// </summary>
    private const string LibObjC = "/usr/lib/libobjc.A.dylib";

    /// <summary>
    /// The WebKit framework.
    /// </summary>
    private const string WebKitPath = "/System/Library/Frameworks/WebKit.framework/WebKit";

    /// <summary>
    /// The loaded Objective-C runtime.
    /// </summary>
    private static readonly IntPtr LibHandle = NativeLibrary.Load(LibObjC);

    /// <summary>
    /// The address of <c>objc_msgSend</c>.
    /// </summary>
    private static readonly IntPtr MsgSend = NativeLibrary.GetExport(LibHandle, "objc_msgSend");

    /// <summary>
    /// The address of <c>objc_msgSend_stret</c>, which x64 uses to return large structs. Zero on arm64.
    /// </summary>
    private static readonly IntPtr MsgSendStret =
        RuntimeInformation.ProcessArchitecture == Architecture.X64 ? NativeLibrary.GetExport(LibHandle, "objc_msgSend_stret") : IntPtr.Zero;

    /// <summary>
    /// Registered selectors by name.
    /// </summary>
    private static readonly Dictionary<string, IntPtr> Selectors = new();

    /// <summary>
    /// Whether the WebKit framework has been loaded.
    /// </summary>
    private static bool _webKitLoaded;

    [DllImport(LibObjC)]
    private static extern IntPtr objc_getClass(string name);

    [DllImport(LibObjC)]
    private static extern IntPtr objc_getProtocol(string name);

    [DllImport(LibObjC)]
    private static extern IntPtr sel_registerName(string name);

    [DllImport(LibObjC)]
    private static extern IntPtr objc_allocateClassPair(IntPtr superclass, string name, nuint extraBytes);

    [DllImport(LibObjC)]
    private static extern void objc_registerClassPair(IntPtr cls);

    [DllImport(LibObjC)]
    private static extern byte class_addMethod(IntPtr cls, IntPtr selector, IntPtr implementation, string types);

    [DllImport(LibObjC)]
    private static extern IntPtr class_replaceMethod(IntPtr cls, IntPtr selector, IntPtr implementation, string types);

    [DllImport(LibObjC)]
    private static extern byte class_addProtocol(IntPtr cls, IntPtr protocol);

    [DllImport(LibObjC)]
    private static extern IntPtr objc_autoreleasePoolPush();

    [DllImport(LibObjC)]
    private static extern void objc_autoreleasePoolPop(IntPtr pool);

    /// <summary>
    /// Loads WebKit into the process so its classes and protocols can be looked up. Safe to call repeatedly.
    /// </summary>
    public static void EnsureWebKitLoaded()
    {
        if (_webKitLoaded)
            return;
        NativeLibrary.Load(WebKitPath);
        _webKitLoaded = true;
    }

    /// <summary>
    /// Looks up a class by name.
    /// </summary>
    /// <param name="name">The Objective-C class name.</param>
    /// <returns>The class pointer.</returns>
    /// <exception cref="InvalidOperationException">No class with that name is loaded.</exception>
    public static IntPtr Class(string name)
    {
        var cls = objc_getClass(name);
        return cls != IntPtr.Zero ? cls : throw new InvalidOperationException($"Objective-C class '{name}' is not loaded.");
    }

    /// <summary>
    /// Gets the selector for a method name, caching it.
    /// </summary>
    /// <param name="name">The selector name, such as <c>loadRequest:</c>.</param>
    /// <returns>The registered selector.</returns>
    public static IntPtr Selector(string name)
    {
        if (!Selectors.TryGetValue(name, out var selector))
            Selectors[name] = selector = sel_registerName(name);
        return selector;
    }

    /// <summary>
    /// Defines an <c>NSObject</c> subclass implemented by unmanaged C# callbacks, or rebinds the methods of
    /// one defined earlier in this process.
    /// </summary>
    /// <param name="name">The class name.</param>
    /// <param name="protocol">A protocol the class adopts, or <see langword="null"/>.</param>
    /// <param name="methods">The selector, implementation pointer and type encoding of each method.</param>
    /// <returns>The class pointer.</returns>
    public static IntPtr DefineClass(string name, string? protocol, params (string Selector, IntPtr Implementation, string Types)[] methods)
    {
        var existing = objc_getClass(name);
        if (existing != IntPtr.Zero)
        {
            foreach (var (selector, implementation, types) in methods)
                class_replaceMethod(existing, Selector(selector), implementation, types);
            return existing;
        }

        var cls = objc_allocateClassPair(Class("NSObject"), name, 0);
        foreach (var (selector, implementation, types) in methods)
            class_addMethod(cls, Selector(selector), implementation, types);
        if (protocol is not null)
        {
            var protocolPtr = objc_getProtocol(protocol);
            if (protocolPtr != IntPtr.Zero)
                class_addProtocol(cls, protocolPtr);
        }
        objc_registerClassPair(cls);
        return cls;
    }

    /// <summary>
    /// Pushes an autorelease pool; dispose the result to drain it.
    /// </summary>
    /// <returns>A scope that pops the pool when disposed.</returns>
    public static AutoreleasePool Pool() => new(objc_autoreleasePoolPush());

    /// <summary>
    /// Sends <c>[[cls alloc] init]</c>.
    /// </summary>
    /// <param name="cls">The class to instantiate.</param>
    /// <returns>An owned instance.</returns>
    public static IntPtr New(IntPtr cls) => Send(Send(cls, "alloc"), "init");

    /// <summary>
    /// Sends <c>alloc</c> to a class looked up by name.
    /// </summary>
    /// <param name="className">The class name.</param>
    /// <returns>An owned, uninitialized instance.</returns>
    public static IntPtr Alloc(string className) => Send(Class(className), "alloc");

    /// <summary>
    /// Sends <c>release</c> to an object, ignoring null pointers.
    /// </summary>
    /// <param name="obj">The object to release.</param>
    public static void Release(IntPtr obj)
    {
        if (obj != IntPtr.Zero)
            Send(obj, "release");
    }

    /// <summary>
    /// Sends <c>retain</c> to an object.
    /// </summary>
    /// <param name="obj">The object to retain.</param>
    /// <returns>The same object.</returns>
    public static IntPtr Retain(IntPtr obj) => obj != IntPtr.Zero ? Send(obj, "retain") : obj;

    /// <summary>
    /// Sends a message with no arguments that returns an object or nothing.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <returns>The returned object, or garbage for <c>void</c> methods.</returns>
    public static IntPtr Send(IntPtr obj, string selector) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr>)MsgSend)(obj, Selector(selector));

    /// <summary>
    /// Sends a message with one object argument.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <param name="arg">The argument.</param>
    /// <returns>The returned object, or garbage for <c>void</c> methods.</returns>
    public static IntPtr Send(IntPtr obj, string selector, IntPtr arg) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr>)MsgSend)(obj, Selector(selector), arg);

    /// <summary>
    /// Sends a message with two object arguments.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <param name="arg1">The first argument.</param>
    /// <param name="arg2">The second argument.</param>
    /// <returns>The returned object, or garbage for <c>void</c> methods.</returns>
    public static IntPtr Send(IntPtr obj, string selector, IntPtr arg1, IntPtr arg2) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr>)MsgSend)(obj, Selector(selector), arg1, arg2);

    /// <summary>
    /// Sends a message with one <c>BOOL</c> argument.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <param name="value">The argument.</param>
    public static void SendBool(IntPtr obj, string selector, bool value) =>
        ((delegate* unmanaged<IntPtr, IntPtr, byte, void>)MsgSend)(obj, Selector(selector), value ? (byte)1 : (byte)0);

    /// <summary>
    /// Sends a message with one <c>NSUInteger</c> argument.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <param name="value">The argument.</param>
    public static void SendUInt(IntPtr obj, string selector, nuint value) =>
        ((delegate* unmanaged<IntPtr, IntPtr, nuint, void>)MsgSend)(obj, Selector(selector), value);

    /// <summary>
    /// Sends a message with one object argument that returns a <c>BOOL</c>.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <param name="arg">The argument.</param>
    /// <returns>The returned flag.</returns>
    public static bool SendReturnsBool(IntPtr obj, string selector, IntPtr arg) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, byte>)MsgSend)(obj, Selector(selector), arg) != 0;

    /// <summary>
    /// Sends a message with no arguments that returns a <c>BOOL</c>.
    /// </summary>
    /// <param name="obj">The receiver.</param>
    /// <param name="selector">The selector name.</param>
    /// <returns>The returned flag.</returns>
    public static bool SendReturnsBool(IntPtr obj, string selector) =>
        ((delegate* unmanaged<IntPtr, IntPtr, byte>)MsgSend)(obj, Selector(selector)) != 0;

    /// <summary>
    /// Checks whether an object implements a selector.
    /// </summary>
    /// <param name="obj">The object, or a class to ask about its class methods.</param>
    /// <param name="selector">The selector name.</param>
    /// <returns><see langword="true"/> when <c>respondsToSelector:</c> says so.</returns>
    public static bool RespondsTo(IntPtr obj, string selector) => SendReturnsBool(obj, "respondsToSelector:", Selector(selector));

    /// <summary>
    /// Calls an Objective-C block that takes one <c>NSInteger</c>, such as a <c>decisionHandler</c>.
    /// </summary>
    /// <param name="block">The block pointer.</param>
    /// <param name="value">The argument.</param>
    public static void InvokeBlock(IntPtr block, nint value)
    {
        var invoke = *(IntPtr*)(block + 2 * IntPtr.Size);
        ((delegate* unmanaged<IntPtr, nint, void>)invoke)(block, value);
    }

    /// <summary>
    /// Creates an autoreleased <c>NSError</c>.
    /// </summary>
    /// <param name="domain">The error domain.</param>
    /// <param name="code">The error code.</param>
    /// <returns>The error object.</returns>
    public static IntPtr Error(string domain, nint code) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, nint, IntPtr, IntPtr>)MsgSend)(
            Class("NSError"), Selector("errorWithDomain:code:userInfo:"), String(domain), code, IntPtr.Zero);

    /// <summary>
    /// Sends <c>initWithFrame:configuration:</c>.
    /// </summary>
    /// <param name="obj">The allocated receiver.</param>
    /// <param name="frame">The initial frame.</param>
    /// <param name="configuration">The configuration object.</param>
    /// <returns>The initialized object.</returns>
    public static IntPtr InitWithFrame(IntPtr obj, CGRect frame, IntPtr configuration) =>
        ((delegate* unmanaged<IntPtr, IntPtr, CGRect, IntPtr, IntPtr>)MsgSend)(obj, Selector("initWithFrame:configuration:"), frame, configuration);

    /// <summary>
    /// Sends <c>initWithSource:injectionTime:forMainFrameOnly:</c> to an allocated <c>WKUserScript</c>.
    /// </summary>
    /// <param name="obj">The allocated receiver.</param>
    /// <param name="source">The script source as an <c>NSString</c>.</param>
    /// <param name="injectionTime">0 for document start, 1 for document end.</param>
    /// <param name="mainFrameOnly">Whether to skip subframes.</param>
    /// <returns>The initialized script.</returns>
    public static IntPtr InitUserScript(IntPtr obj, IntPtr source, nint injectionTime, bool mainFrameOnly) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, nint, byte, IntPtr>)MsgSend)(
            obj, Selector("initWithSource:injectionTime:forMainFrameOnly:"), source, injectionTime, mainFrameOnly ? (byte)1 : (byte)0);

    /// <summary>
    /// Sends <c>initWithURL:statusCode:HTTPVersion:headerFields:</c> to an allocated <c>NSHTTPURLResponse</c>.
    /// </summary>
    /// <param name="obj">The allocated receiver.</param>
    /// <param name="url">The response URL.</param>
    /// <param name="statusCode">The HTTP status code.</param>
    /// <param name="httpVersion">The HTTP version as an <c>NSString</c>.</param>
    /// <param name="headers">The header dictionary.</param>
    /// <returns>The initialized response.</returns>
    public static IntPtr InitHttpResponse(IntPtr obj, IntPtr url, nint statusCode, IntPtr httpVersion, IntPtr headers) =>
        ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, nint, IntPtr, IntPtr, IntPtr>)MsgSend)(
            obj, Selector("initWithURL:statusCode:HTTPVersion:headerFields:"), url, statusCode, httpVersion, headers);

    /// <summary>
    /// Creates an autoreleased <c>NSData</c> with a copy of the given bytes.
    /// </summary>
    /// <param name="bytes">The bytes to copy.</param>
    /// <returns>The data object.</returns>
    public static IntPtr Data(ReadOnlySpan<byte> bytes)
    {
        fixed (byte* pointer = bytes)
            return ((delegate* unmanaged<IntPtr, IntPtr, byte*, nuint, IntPtr>)MsgSend)(
                Class("NSData"), Selector("dataWithBytes:length:"), pointer, (nuint)bytes.Length);
    }

    /// <summary>
    /// Creates an autoreleased <c>NSDictionary</c> of strings.
    /// </summary>
    /// <param name="entries">The keys and values.</param>
    /// <returns>The dictionary.</returns>
    public static IntPtr Dictionary(IReadOnlyList<KeyValuePair<string, string>> entries)
    {
        var keys = new IntPtr[entries.Count];
        var values = new IntPtr[entries.Count];
        for (var i = 0; i < entries.Count; i++)
        {
            keys[i] = String(entries[i].Key);
            values[i] = String(entries[i].Value);
        }
        fixed (IntPtr* keysPtr = keys)
        fixed (IntPtr* valuesPtr = values)
            return ((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, IntPtr*, nuint, IntPtr>)MsgSend)(
                Class("NSDictionary"), Selector("dictionaryWithObjects:forKeys:count:"), valuesPtr, keysPtr, (nuint)entries.Count);
    }

    /// <summary>
    /// Creates an autoreleased <c>NSNumber</c> holding a boolean.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The number object.</returns>
    public static IntPtr Bool(bool value) =>
        ((delegate* unmanaged<IntPtr, IntPtr, byte, IntPtr>)MsgSend)(Class("NSNumber"), Selector("numberWithBool:"), value ? (byte)1 : (byte)0);

    /// <summary>
    /// Creates an autoreleased <c>NSString</c>.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <returns>The string object.</returns>
    public static IntPtr String(string value)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(value);
        try
        {
            return Send(Class("NSString"), "stringWithUTF8String:", utf8);
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    /// <summary>
    /// Reads an <c>NSString</c>, or the <c>description</c> of any other object, as a managed string.
    /// </summary>
    /// <param name="obj">The object to read.</param>
    /// <returns>The text, or an empty string for nil.</returns>
    public static string ToManagedString(IntPtr obj)
    {
        if (obj == IntPtr.Zero)
            return string.Empty;
        var text = SendReturnsBool(obj, "isKindOfClass:", Class("NSString")) ? obj : Send(obj, "description");
        return Marshal.PtrToStringUTF8(Send(text, "UTF8String")) ?? string.Empty;
    }

    /// <summary>
    /// Reads the <c>bounds</c> of a view.
    /// </summary>
    /// <param name="view">The view.</param>
    /// <returns>Its bounds in points.</returns>
    public static CGRect Bounds(IntPtr view)
    {
        if (MsgSendStret == IntPtr.Zero)
            return ((delegate* unmanaged<IntPtr, IntPtr, CGRect>)MsgSend)(view, Selector("bounds"));
        CGRect result;
        ((delegate* unmanaged<CGRect*, IntPtr, IntPtr, void>)MsgSendStret)(&result, view, Selector("bounds"));
        return result;
    }

    /// <summary>
    /// An autorelease pool scope created by <see cref="Pool"/>.
    /// </summary>
    /// <param name="handle">The pool token returned by <c>objc_autoreleasePoolPush</c>.</param>
    public readonly struct AutoreleasePool(IntPtr handle) : IDisposable
    {
        /// <summary>
        /// Drains the pool.
        /// </summary>
        public void Dispose() => objc_autoreleasePoolPop(handle);
    }
}
