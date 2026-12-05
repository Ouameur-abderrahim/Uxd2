# Body-tracking models

| File | Source | License |
|---|---|---|
| `pose_detection.onnx` | BlazePose detector, https://huggingface.co/unity/inference-engine-blaze-pose (models/pose_detection.onnx) | Apache-2.0 |
| `pose_landmarks_detector_full.onnx` | BlazePose landmark model (full), same repository (models/pose_landmarks_detector_full.onnx) | Apache-2.0 |
| `blazepose_anchors.csv` | SSD anchors, same repository (data/anchors.csv) | Apache-2.0 |
| `Tests/EditMode/TestData/blazepose_test_pose.jpg` | Sample image of the same repository (images/pose.jpg), used only by an automated test | Apache-2.0 (as published in the repository) |

The models were published by Unity Technologies and are derived from Google's MediaPipe
Pose Landmarker (Apache-2.0). Downloaded unmodified on 2026-11-15. Apache-2.0 text:
https://www.apache.org/licenses/LICENSE-2.0
