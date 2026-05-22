import cv2
import mediapipe as mp
import numpy as np
from datetime import datetime
import logging
from typing import Dict, Any, Optional

logging.basicConfig(level=logging.WARNING)
logger = logging.getLogger(__name__)

class MouthMonitor:
    def __init__(self, config: Dict[str, Any]):
        self.mp_face_mesh = mp.solutions.face_mesh
        self.face_mesh = self.mp_face_mesh.FaceMesh(
            max_num_faces=1,
            refine_landmarks=True,
            min_detection_confidence=0.5,
            min_tracking_confidence=0.5,
            static_image_mode=False
        )
        
        mouth_cfg = config.get('detection', {}).get('mouth', {})
        self.mouth_threshold = mouth_cfg.get('movement_threshold', 5)
        self.mar_threshold = mouth_cfg.get('mar_threshold', 0.15)
        self.alert_cooldown = mouth_cfg.get('alert_cooldown_seconds', 3.0)
        
        self.mouth_movement_count = 0
        self.last_mouth_time: Optional[datetime] = None
        self.alert_logger = None
        
        self.frame_skip = mouth_cfg.get('frame_skip', 5)
        self.frame_count = 0
        self.last_mouth_state = False
        self.max_frame_width = 640
        
        self.MOUTH_LANDMARKS = {
            'upper_inner': 13,
            'lower_inner': 14,
            'right_corner': 78,
            'left_corner': 306,
        }
        
    def set_alert_logger(self, alert_logger):
        self.alert_logger = alert_logger

    def _calculate_mar(self, face_landmarks, frame_width: int, frame_height: int) -> float:
        upper_y = face_landmarks.landmark[self.MOUTH_LANDMARKS['upper_inner']].y * frame_height
        lower_y = face_landmarks.landmark[self.MOUTH_LANDMARKS['lower_inner']].y * frame_height
        right_x = face_landmarks.landmark[self.MOUTH_LANDMARKS['right_corner']].x * frame_width
        left_x = face_landmarks.landmark[self.MOUTH_LANDMARKS['left_corner']].x * frame_width
        
        mouth_height = abs(lower_y - upper_y)
        mouth_width = abs(right_x - left_x)
        
        if mouth_width == 0:
            return 0.0
            
        return mouth_height / mouth_width
    
    def monitor_mouth(self, frame: np.ndarray) -> bool:
        self.frame_count += 1
        
        if self.frame_count % self.frame_skip != 0:
            return self.last_mouth_state
            
        try:
            if frame is None or frame.size == 0:
                return self.last_mouth_state
                
            height, width = frame.shape[:2]
            
            if width > self.max_frame_width:
                scale = self.max_frame_width / width
                new_width = self.max_frame_width
                new_height = int(height * scale)
                frame = cv2.resize(frame, (new_width, new_height), interpolation=cv2.INTER_AREA)
                height, width = new_height, new_width 
                
            rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            results = self.face_mesh.process(rgb_frame)
            
            if not results.multi_face_landmarks:
                self.last_mouth_state = False
                return False
                
            face_landmarks = results.multi_face_landmarks[0]
            
            mar = self._calculate_mar(face_landmarks, width, height)
            
            is_moving = mar > self.mar_threshold
            
            if is_moving:
                self.mouth_movement_count += 1
                
                if self.mouth_movement_count > self.mouth_threshold and self.alert_logger:
                    current_time = datetime.now()
                    
                    time_since_last_alert = (
                        (current_time - self.last_mouth_time).total_seconds() 
                        if self.last_mouth_time else float('inf')
                    )
                    
                    if time_since_last_alert > self.alert_cooldown:
                        self.alert_logger.log_alert(
                            "MOUTH_MOVEMENT", 
                            f"Excessive mouth movement detected (MAR: {mar:.2f})"
                        )
                        self.last_mouth_time = current_time
                    
                    self.mouth_movement_count = 0
                    
                self.last_mouth_state = True
                return True
                
            else:
                self.mouth_movement_count = max(0, self.mouth_movement_count - 1)
                self.last_mouth_state = False
                return False
                
        except Exception as e:
            logger.error(f"Error in monitor_mouth: {str(e)}")
            return self.last_mouth_state
            
    def close(self):
        if hasattr(self, 'face_mesh'):
            self.face_mesh.close()
            
    def __del__(self):
        self.close()