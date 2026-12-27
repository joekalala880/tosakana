// extract_frames.swift <video> <out dir> <start s> <seconds> <fps> <width>
// Pulls frames out of a gameplay video with AVFoundation (no ffmpeg needed), for README clips and contact sheets.
import AVFoundation
import AppKit

let a = CommandLine.arguments
guard a.count == 7, let start = Double(a[3]), let secs = Double(a[4]), let fps = Double(a[5]), let width = Double(a[6]) else {
    print("usage: extract_frames <video> <out dir> <start s> <seconds> <fps> <width>"); exit(1)
}
let asset = AVURLAsset(url: URL(fileURLWithPath: a[1]))
let gen = AVAssetImageGenerator(asset: asset)
gen.appliesPreferredTrackTransform = true
gen.requestedTimeToleranceBefore = .zero
gen.requestedTimeToleranceAfter = .zero
gen.maximumSize = CGSize(width: width, height: width)
try? FileManager.default.createDirectory(atPath: a[2], withIntermediateDirectories: true)
let n = Int(secs * fps)
var written = 0
for i in 0..<n {
    let t = CMTime(seconds: start + Double(i) / fps, preferredTimescale: 600)
    guard let cg = try? gen.copyCGImage(at: t, actualTime: nil) else { continue }
    let rep = NSBitmapImageRep(cgImage: cg)
    guard let jpg = rep.representation(using: .jpeg, properties: [.compressionFactor: 0.85]) else { continue }
    try? jpg.write(to: URL(fileURLWithPath: String(format: "%@/f_%05d.jpg", a[2], i)))
    written += 1
}
print("wrote \(written) of \(n) frames to \(a[2])")
