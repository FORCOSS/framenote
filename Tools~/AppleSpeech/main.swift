import Foundation
import Speech

// A separate executable owns its privacy declaration. Never modify the Unity bundle.
guard CommandLine.arguments.count == 4 else { exit(64) }
let input = URL(fileURLWithPath: CommandLine.arguments[1])
let output = URL(fileURLWithPath: CommandLine.arguments[2])
let locale = Locale(identifier: CommandLine.arguments[3])
guard FileManager.default.fileExists(atPath: input.path) else { exit(66) }
guard let recognizer = SFSpeechRecognizer(locale: locale),
      recognizer.supportsOnDeviceRecognition else { exit(69) }
var task: SFSpeechRecognitionTask?
SFSpeechRecognizer.requestAuthorization { status in
    guard status == .authorized else { exit(77) }
    DispatchQueue.main.async {
        let request = SFSpeechURLRecognitionRequest(url: input)
        request.requiresOnDeviceRecognition = true
        request.shouldReportPartialResults = false
        task = recognizer.recognitionTask(with: request) { result, error in
            if error != nil { exit(70) }
            guard let result = result, result.isFinal else { return }
            do {
                try result.bestTranscription.formattedString.write(to: output, atomically: true, encoding: .utf8)
                exit(0)
            } catch { exit(73) }
        }
    }
}
DispatchQueue.main.asyncAfter(deadline: .now() + 170) { exit(75) }
dispatchMain()
