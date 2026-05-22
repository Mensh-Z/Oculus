import cv2
import mediapipe as mp
import numpy as np
from datetime import datetime

class EyeTracker:
    def __init__(self, config):
        self.mp_face_mesh = mp.solutions.face_mesh
        self.face_mesh = self.mp_face_mesh.FaceMesh(
            max_num_faces=1,
            refine_landmarks=True,
            min_detection_confidence=0.5,
            min_tracking_confidence=0.5,
            static_image_mode=False)
        
        self.config = config
        self.eye_threshold = config['detection']['eyes']['gaze_threshold']
        self.last_gaze_change = datetime.now()
        self.gaze_direction = "Center"
        self.eye_ratio = 0.3
        self.gaze_changes = 0
        self.alert_logger = None
        
        # Landmark indices for left and right eyes
        self.LEFT_EYE_INDICES = [33, 160, 158, 133, 153, 144]
        self.RIGHT_EYE_INDICES = [362, 385, 387, 263, 373, 380]
        
        # For EAR (Eye Aspect Ratio) calculation
        self.EYE_ASPECT_RATIO_THRESH = 0.3
        self.EYE_ASPECT_RATIO_CONSEC_FRAMES = 3
        
        # Performance optimization
        self.frame_skip = 3
        self.frame_count = 0
        self.last_results = None
        
        # ========== تتبع النظر الطويل يمين/شمال ==========
        self.gaze_away_start = None  # وقت بداية النظر بعيداً
        self.gaze_away_threshold = 2.0  # ثانيتين نظر مستمر = مخالفة
        self.is_gazing_away = False  # حالة النظر بعيداً
        self.last_gaze_away_alert = None  # آخر تنبيه

    def set_alert_logger(self, alert_logger):
        self.alert_logger = alert_logger

    def _calculate_ear(self, eye_points):
        """Calculate Eye Aspect Ratio"""
        try:
            A = np.linalg.norm(eye_points[1] - eye_points[5])
            B = np.linalg.norm(eye_points[2] - eye_points[4])
            C = np.linalg.norm(eye_points[0] - eye_points[3])
            
            if C == 0:
                return 0.3
            
            ear = (A + B) / (2.0 * C)
            return ear
        except:
            return 0.3

    def track_eyes(self, frame):
        """Track eyes with gaze away detection"""
        self.frame_count += 1
        
        # Skip frames for performance
        if self.frame_count % self.frame_skip != 0:
            if self.last_results:
                return self.last_results
            return self.gaze_direction, self.eye_ratio, self.is_gazing_away
        
        try:
            if frame is None or frame.size == 0:
                return self.gaze_direction, self.eye_ratio, self.is_gazing_away
            
            # Resize for faster processing
            height, width = frame.shape[:2]
            if width > 640:
                scale = 640 / width
                new_width = 640
                new_height = int(height * scale)
                frame = cv2.resize(frame, (new_width, new_height))
            
            rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            results = self.face_mesh.process(rgb_frame)
            
            if not results.multi_face_landmarks:
                self.last_results = (self.gaze_direction, self.eye_ratio, self.is_gazing_away)
                return self.gaze_direction, self.eye_ratio, self.is_gazing_away
            
            face_landmarks = results.multi_face_landmarks[0]
            frame_h, frame_w = frame.shape[:2]
            
            # Get eye landmarks
            left_eye_coords = np.array([(face_landmarks.landmark[i].x * frame_w, 
                                       face_landmarks.landmark[i].y * frame_h) 
                                      for i in self.LEFT_EYE_INDICES])
            
            right_eye_coords = np.array([(face_landmarks.landmark[i].x * frame_w, 
                                        face_landmarks.landmark[i].y * frame_h) 
                                       for i in self.RIGHT_EYE_INDICES])
            
            # Calculate Eye Aspect Ratio
            left_ear = self._calculate_ear(left_eye_coords)
            right_ear = self._calculate_ear(right_eye_coords)
            self.eye_ratio = (left_ear + right_ear) / 2.0
            
            # Calculate gaze direction
            left_eye_center = np.mean(left_eye_coords, axis=0)
            right_eye_center = np.mean(right_eye_coords, axis=0)
            
            nose_tip = np.array([face_landmarks.landmark[4].x * frame_w,
                                face_landmarks.landmark[4].y * frame_h])
            
            left_diff = left_eye_center[0] - nose_tip[0]
            right_diff = right_eye_center[0] - nose_tip[0]
            horiz_diff = (left_diff + right_diff) / 2.0
            
            # Determine gaze direction with stricter thresholds
            new_gaze = "Center"
            if horiz_diff < -20:  # Looking left (increased from -15)
                new_gaze = "Left"
            elif horiz_diff > 20:  # Looking right (increased from 15)
                new_gaze = "Right"
            
            # ========== تتبع النظر بعيداً لمدة طويلة ==========
            current_time = datetime.now()
            
            if new_gaze in ["Left", "Right"]:
                # بدأ ينظر بعيداً
                if self.gaze_away_start is None:
                    self.gaze_away_start = current_time
                    self.is_gazing_away = False
                else:
                    # حساب المدة
                    gaze_away_duration = (current_time - self.gaze_away_start).total_seconds()
                    
                    # إذا تجاوز الحد المسموح
                    if gaze_away_duration >= self.gaze_away_threshold:
                        self.is_gazing_away = True
                        
                        # تنبيه (مرة واحدة كل 5 ثواني لتجنب التكرار)
                        if (self.last_gaze_away_alert is None or 
                            (current_time - self.last_gaze_away_alert).total_seconds() > 5):
                            
                            if self.alert_logger:
                                self.alert_logger.log_alert(
                                    "GAZE_AWAY",
                                    f"Looking {new_gaze.lower()} for {gaze_away_duration:.1f} seconds"
                                )
                            self.last_gaze_away_alert = current_time
                    else:
                        self.is_gazing_away = False
            else:
                # رجع ينظر للوسط - إعادة تعيين
                self.gaze_away_start = None
                self.is_gazing_away = False
            
            # Update gaze changes for other tracking
            if new_gaze != self.gaze_direction:
                self.gaze_changes += 1
                self.gaze_direction = new_gaze
                self.last_gaze_change = current_time
            
            self.last_results = (self.gaze_direction, self.eye_ratio, self.is_gazing_away)
            return self.gaze_direction, self.eye_ratio, self.is_gazing_away
            
        except Exception as e:
            if self.last_results:
                return self.last_results
            return self.gaze_direction, self.eye_ratio, self.is_gazing_away
    
    def __del__(self):
        """Cleanup resources"""
        if hasattr(self, 'face_mesh'):
            self.face_mesh.close()