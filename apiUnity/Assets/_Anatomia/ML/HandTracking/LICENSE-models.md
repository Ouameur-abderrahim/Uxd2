# Hand-tracking models

| File | Source | License |
|---|---|---|
| `hand_detector.onnx` | BlazeHand palm detector, https://huggingface.co/unity/inference-engine-blaze-hand (models/hand_detector.onnx) | Apache-2.0 |
| `hand_landmarks_detector.onnx` | BlazeHand landmark model, same repository (models/hand_landmarks_detector.onnx) | Apache-2.0 |
| `blazehand_anchors.csv` | SSD anchors, same repository (data/anchors.csv) | Apache-2.0 |
| `Tests/EditMode/TestData/blazehand_test_hand.jpg` | Sample image of the same repository (images/hand.jpg), used only by an automated test | Apache-2.0 (as published in the repository) |

The models were published by Unity Technologies and are derived from Google's MediaPipe
Hand Landmarker (Apache-2.0). Downloaded unmodified on 2026-11-14. Apache-2.0 text:
https://www.apache.org/licenses/LICENSE-2.0
