// TOSAKANA: turn a folder of numbered JPG frames (from a -filmSeconds run) into an H.264 .mp4, with Apple's own
// AVFoundation (no ffmpeg download needed).
// Build: swiftc -O frames2mp4.swift -o frames2mp4      Use: frames2mp4 <frames folder> <out.mp4> [fps=30]
import AVFoundation
import AppKit

let args = CommandLine.arguments
guard args.count >= 3 else { print("usage: frames2mp4 <folder> <out.mp4> [fps]"); exit(1) }
let folder = URL(fileURLWithPath: args[1]), out = URL(fileURLWithPath: args[2])
let fps = Int32(args.count > 3 ? Int(args[3]) ?? 30 : 30)
let files = (try FileManager.default.contentsOfDirectory(atPath: folder.path)).filter { $0.hasSuffix(".jpg") }.sorted()
guard let first = files.first, let img0 = NSImage(contentsOf: folder.appendingPathComponent(first)),
      let cg0 = img0.cgImage(forProposedRect: nil, context: nil, hints: nil) else { print("no frames in \(folder.path)"); exit(1) }
let w = cg0.width & ~1, h = cg0.height & ~1
try? FileManager.default.removeItem(at: out)
let writer = try AVAssetWriter(outputURL: out, fileType: .mp4)
let input = AVAssetWriterInput(mediaType: .video, outputSettings: [
    AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: w, AVVideoHeightKey: h,
    AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 8_000_000]])
let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: [
    kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32ARGB, kCVPixelBufferWidthKey as String: w, kCVPixelBufferHeightKey as String: h])
writer.add(input); writer.startWriting(); writer.startSession(atSourceTime: .zero)
var n: Int64 = 0
for f in files {
    autoreleasepool {
        guard let im = NSImage(contentsOf: folder.appendingPathComponent(f)),
              let cg = im.cgImage(forProposedRect: nil, context: nil, hints: nil) else { return }
        while !input.isReadyForMoreMediaData { usleep(2000) }
        var pb: CVPixelBuffer?
        CVPixelBufferPoolCreatePixelBuffer(nil, adaptor.pixelBufferPool!, &pb)
        guard let buf = pb else { return }
        CVPixelBufferLockBaseAddress(buf, [])
        let ctx = CGContext(data: CVPixelBufferGetBaseAddress(buf), width: w, height: h, bitsPerComponent: 8,
                            bytesPerRow: CVPixelBufferGetBytesPerRow(buf), space: CGColorSpaceCreateDeviceRGB(),
                            bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue)!
        ctx.draw(cg, in: CGRect(x: 0, y: 0, width: w, height: h))
        CVPixelBufferUnlockBaseAddress(buf, [])
        adaptor.append(buf, withPresentationTime: CMTime(value: n, timescale: fps)); n += 1
    }
}
input.markAsFinished()
let done = DispatchSemaphore(value: 0)
writer.finishWriting { done.signal() }
done.wait()
print(writer.status == .completed ? "wrote \(out.path): \(n) frames, \(w)x\(h), \(Double(n) / Double(fps)) s" : "FAILED: \(String(describing: writer.error))")
