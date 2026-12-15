import Foundation
import Speech

// A separate app owns its privacy declaration. Never modify the Unity bundle.
guard CommandLine.arguments.count == 4 else { exit(64) }
let input = URL(fileURLWithPath: CommandLine.arguments[1])
let output = URL(fileURLWithPath: CommandLine.arguments[2])
let locale = Locale(identifier: CommandLine.arguments[3])
guard FileManager.default.fileExists(atPath: input.path) else { exit(66) }
// Launch Services returns its own status, so communicate provider errors separately.
func fail(_ code: Int32) -> Never {
    try? String(code).write(to: output.appendingPathExtension("error"), atomically: true, encoding: .utf8)
    exit(code)
}

guard let recognizer = SFSpeechRecognizer(locale: locale),
      recognizer.supportsOnDeviceRecognition else { fail(69) }
var task: SFSpeechRecognitionTask?
// Unity deletes the input when a draft closes or transcription is cancelled.
let cancellation = DispatchSource.makeTimerSource(queue: .main)
cancellation.schedule(deadline: .now() + 0.5, repeating: 0.5)
cancellation.setEventHandler {
    if !FileManager.default.fileExists(atPath: input.path) {
        task?.cancel()
        exit(0)
    }
}
cancellation.resume()
SFSpeechRecognizer.requestAuthorization { status in
    guard status == .authorized else { fail(77) }
    DispatchQueue.main.async {
        let request = SFSpeechURLRecognitionRequest(url: input)
        request.requiresOnDeviceRecognition = true
        request.shouldReportPartialResults = false
        task = recognizer.recognitionTask(with: request) { result, error in
            if error != nil { fail(70) }
            guard let result = result, result.isFinal else { return }
            do {
                try result.bestTranscription.formattedString.write(to: output, atomically: true, encoding: .utf8)
                exit(0)
            } catch { fail(73) }
        }
    }
}
DispatchQueue.main.asyncAfter(deadline: .now() + 170) { fail(75) }
dispatchMain()
