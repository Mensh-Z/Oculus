import cv2
import torch
from facenet_pytorch import MTCNN
from datetime import datetime
import logging
from typing import Dict, Any, Optional

logging.basicConfig(level=logging.WARNING)
logger = logging.getLogger(__name__)

class FaceDetector:
    def __init__(self, config: Dict[str, Any]):
        self.device = torch.device('cuda:0' if torch.cuda.is_available() else 'cpu')
        
        self.detector = MTCNN(
            keep_all=False,
            post_process=False,
            min_face_size=60,
            thresholds=[0.7, 0.8, 0.8],
            device=self.device,
            selection_method='probability'
        )
        
        face_cfg = config.get('detection', {}).get('face', {})
        self.detection_interval = face_cfg.get('detection_interval', 5)
        self.min_confidence = face_cfg.get('min_confidence', 0.9)
        self.absence_threshold = face_cfg.get('absence_threshold_seconds', 5.0)
        
        self.frame_count = 0
        self.is_face_currently_present = False
        self.last_detection_state = False
        self.face_left_time: Optional[datetime] = None
        self.alert_sent_for_absence = False
        self.alert_logger = None
        
        self.max_process_width = 640

    def set_alert_logger(self, alert_logger):
        self.alert_logger = alert_logger

    def detect_face(self, frame) -> bool:
        self.frame_count += 1
        
        if self.frame_count % self.detection_interval != 0:
            return self.is_face_currently_present
            
        try:
            if frame is None or frame.size == 0:
                return self.is_face_currently_present
            
            height, width = frame.shape[:2]
            process_frame = frame
            
            if width > self.max_process_width:
                scale = self.max_process_width / width
                new_width = self.max_process_width
                new_height = int(height * scale)
                process_frame = cv2.resize(frame, (new_width, new_height), interpolation=cv2.INTER_AREA)
            
            rgb_frame = cv2.cvtColor(process_frame, cv2.COLOR_BGR2RGB)
            
            boxes, probs = self.detector.detect(rgb_frame)
            
            face_detected = False
            if boxes is not None and len(boxes) > 0:
                if probs[0] is not None and probs[0] > self.min_confidence:
                    face_detected = True
            
            self._handle_alert_logic(face_detected)
            
            return self.is_face_currently_present
            
        except Exception as e:
            logger.error(f"Error in detect_face: {str(e)}")
            return self.is_face_currently_present

    def _handle_alert_logic(self, face_detected: bool):
        current_time = datetime.now()
        
        if face_detected:
            if not self.is_face_currently_present:
                if self.face_left_time:
                    disappearance_duration = (current_time - self.face_left_time).total_seconds()
                    
                    if disappearance_duration > self.absence_threshold and self.alert_logger:
                        self.alert_logger.log_alert(
                            "FACE_REAPPEARED",
                            f"Face reappeared after {disappearance_duration:.1f} seconds"
                        )
                
                self.face_left_time = None
                self.alert_sent_for_absence = False
            
            self.is_face_currently_present = True
            
        else:
            if self.is_face_currently_present:
                self.face_left_time = current_time
                self.is_face_currently_present = False
            
            if self.face_left_time and not self.alert_sent_for_absence:
                time_gone = (current_time - self.face_left_time).total_seconds()
                
                if time_gone > self.absence_threshold:
                    if self.alert_logger:
                        self.alert_logger.log_alert(
                            "FACE_DISAPPEARED",
                            f"Face disappeared for more than {self.absence_threshold} seconds"
                        )
                    self.alert_sent_for_absence = True  

    def __del__(self):
        if hasattr(self, 'device') and self.device.type == 'cuda':
            torch.cuda.empty_cache()