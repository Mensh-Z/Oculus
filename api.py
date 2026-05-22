from fastapi import FastAPI, File, UploadFile
from ultralytics import YOLO
import cv2
import numpy as np
import io
from PIL import Image
import torch
from facenet_pytorch import MTCNN

app = FastAPI()

print("⏳ Initializing AI Models (YOLO & MTCNN)...")

yolo_model = YOLO('models/yolov8n.pt') 

device = torch.device('cuda:0' if torch.cuda.is_available() else 'cpu')
mtcnn = MTCNN(keep_all=True, device=device)

print("✅ All Models loaded on:", device)

@app.get("/")
def home():
    return {"status": "AI Server is ready", "device": str(device)}

@app.post("/detect")
async def process_frame(file: UploadFile = File(...)):
    try:
        contents = await file.read()
        img = Image.open(io.BytesIO(contents)).convert("RGB")

        frame = cv2.cvtColor(np.array(img), cv2.COLOR_RGB2BGR)

        boxes, probs = mtcnn.detect(img)
        face_count = 0 if boxes is None else len(boxes)

        yolo_results = yolo_model(frame, conf=0.5, verbose=False)

        phone_detected = False

        for r in yolo_results:
            for box in r.boxes:
                cls = int(box.cls[0])
                if yolo_model.names[cls] == 'cell phone':
                    phone_detected = True

        return {
            "face_count": face_count,
            "phone_detected": phone_detected,
            "violation_level": "High" if phone_detected or face_count > 1 else "None",
            "message": "Detection Complete"
        }

    except Exception as e:
        return {"error": str(e)}
    except Exception as e:
        return {"error": str(e)}