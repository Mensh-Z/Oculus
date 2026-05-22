import cv2
import yaml
import numpy as np
from datetime import datetime
from detection.face_detection import FaceDetector
from detection.eye_tracking import EyeTracker
from detection.mouth_detection import MouthMonitor
from detection.object_detection import ObjectDetector
from detection.multi_face import MultiFaceDetector
from detection.audio_detection import AudioMonitor
from utils.video_utils import VideoRecorder
from utils.screen_capture import ScreenRecorder
from utils.logging import AlertLogger
from utils.alert_system import AlertSystem
from utils.violation_logger import ViolationLogger
from utils.screenshot_utils import ViolationCapturer
from reporting.report_generator import ReportGenerator
from facenet_pytorch import MTCNN
import torch


def load_config():
    with open('config/config.yaml') as f:
        return yaml.safe_load(f)


class AutoMultiStudentTracker:
    
    
    def __init__(self, config, num_students=4):
        self.config = config
        self.num_students = num_students
        self.device = torch.device('cuda:0' if torch.cuda.is_available() else 'cpu')
        
       
        self.face_detector = MTCNN(
            keep_all=True,
            post_process=False,
            min_face_size=80,  
            thresholds=[0.7, 0.8, 0.8], 
            device=self.device
        )
        
        
        self.student_names = [
            'Student ID 1',
            'Student ID 2', 
            'Student ID 3',
            'Student ID 4'
        ]
        
       
        self.tracked_faces = {}
        self.detection_interval = 5 
        
        
        self.violation_status = {}  
    
    def detect_all_faces(self, frame):
        
        rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
        boxes, probs = self.face_detector.detect(rgb_frame)
        
        detected_faces = []
        
        if boxes is not None and len(boxes) > 0:
            for i, (box, prob) in enumerate(zip(boxes, probs)):
                if prob > 0.95: 
                    x1, y1, x2, y2 = box.astype(int)
                    
                   
                    x1, y1 = max(0, x1), max(0, y1)
                    x2, y2 = min(frame.shape[1], x2), min(frame.shape[0], y2)
                    
                
                    width = x2 - x1
                    height = y2 - y1
                    area = width * height
                    
                    
                    if area < 5000 or area > 200000:
                        continue
                    
                    
                    aspect_ratio = width / height if height > 0 else 0
                    if aspect_ratio < 0.5 or aspect_ratio > 2.0:
                        continue
                    
                    face_data = {
                        'box': (x1, y1, x2, y2),
                        'confidence': float(prob),
                        'center': ((x1 + x2) // 2, (y1 + y2) // 2),
                        'area': area
                    }
                    
                    
                    is_duplicate = False
                    for existing_face in detected_faces:
                        if self._faces_overlap(face_data, existing_face):
                            
                            if face_data['confidence'] > existing_face['confidence']:
                                detected_faces.remove(existing_face)
                            else:
                                is_duplicate = True
                            break
                    
                    if not is_duplicate:
                        detected_faces.append(face_data)
        
        
        detected_faces.sort(key=lambda x: x['center'][0])
        
       
        return detected_faces[:self.num_students]
    
    def _faces_overlap(self, face1, face2, threshold=0.3):
        """التحقق من تداخل وجهين"""
        x1_1, y1_1, x2_1, y2_1 = face1['box']
        x1_2, y1_2, x2_2, y2_2 = face2['box']
        
        
        x_overlap = max(0, min(x2_1, x2_2) - max(x1_1, x1_2))
        y_overlap = max(0, min(y2_1, y2_2) - max(y1_1, y1_2))
        overlap_area = x_overlap * y_overlap
        
        
        area1 = (x2_1 - x1_1) * (y2_1 - y1_1)
        area2 = (x2_2 - x1_2) * (y2_2 - y1_2)
        min_area = min(area1, area2)
        
        if min_area == 0:
            return False
        
        overlap_ratio = overlap_area / min_area
        return overlap_ratio > threshold
    
    def assign_face_ids(self, detected_faces):
        """ربط الوجوه المكتشفة بمعرفات ثابتة"""
        if not self.tracked_faces:
            
            for i, face in enumerate(detected_faces):
                face_id = f"STUDENT_{i+1:03d}"
                self.tracked_faces[face_id] = {
                    'center': face['center'],
                    'box': face['box'],
                    'name': self.student_names[i] if i < len(self.student_names) else f"Student {i+1}",
                    'last_seen': datetime.now(),
                    'confidence': face['confidence']
                }
                face['id'] = face_id
                face['name'] = self.tracked_faces[face_id]['name']
        else:
            
            matched_ids = set()
            
            for face in detected_faces:
                best_match = None
                min_distance = float('inf')
                
                
                for face_id, tracked in self.tracked_faces.items():
                    if face_id in matched_ids:
                        continue
                    
                    distance = self._calculate_distance(face['center'], tracked['center'])
                    if distance < min_distance and distance < 150:  # عتبة المسافة
                        min_distance = distance
                        best_match = face_id
                
                if best_match:
                    
                    self.tracked_faces[best_match]['center'] = face['center']
                    self.tracked_faces[best_match]['box'] = face['box']
                    self.tracked_faces[best_match]['last_seen'] = datetime.now()
                    self.tracked_faces[best_match]['confidence'] = face['confidence']
                    face['id'] = best_match
                    face['name'] = self.tracked_faces[best_match]['name']
                    matched_ids.add(best_match)
                else:
                    
                    if len(self.tracked_faces) < self.num_students:
                        face_id = f"STUDENT_{len(self.tracked_faces)+1:03d}"
                        idx = len(self.tracked_faces)
                        self.tracked_faces[face_id] = {
                            'center': face['center'],
                            'box': face['box'],
                            'name': self.student_names[idx] if idx < len(self.student_names) else f"Student {idx+1}",
                            'last_seen': datetime.now(),
                            'confidence': face['confidence']
                        }
                        face['id'] = face_id
                        face['name'] = self.tracked_faces[face_id]['name']
                        matched_ids.add(face_id)
        
        return detected_faces
    
    def _calculate_distance(self, point1, point2):
        """حساب المسافة بين نقطتين"""
        return np.sqrt((point1[0] - point2[0])**2 + (point1[1] - point2[1])**2)


def extract_face_region(frame, box, padding=60):
    """استخراج منطقة الوجه مع padding أكبر"""
    x1, y1, x2, y2 = box
    h, w = frame.shape[:2]
    
    # إضافة padding أكبر
    x1 = max(0, x1 - padding)
    y1 = max(0, y1 - padding)
    x2 = min(w, x2 + padding)
    y2 = min(h, y2 + padding)
    
    return frame[y1:y2, x1:x2]


def draw_face_info(frame, face, results, violation_type=None, violation_active=False):
    """رسم معلومات الوجه والنتائج مع تتبع المخالفات"""
    x1, y1, x2, y2 = face['box']
    
    
    padding = 20
    x1_expanded = max(0, x1 - padding)
    y1_expanded = max(0, y1 - padding)
    x2_expanded = min(frame.shape[1], x2 + padding)
    y2_expanded = min(frame.shape[0], y2 + padding)
    
    
    if violation_active or violation_type:
        color = (0, 0, 255)  
        thickness = 4
        box_label = "VIOLATION!"
    else:
        color = (0, 255, 0)  
        thickness = 3
        box_label = "OK"
    
    
    cv2.rectangle(frame, (x1_expanded, y1_expanded), (x2_expanded, y2_expanded), color, thickness)
    
    
    corner_length = 20
    
    cv2.line(frame, (x1_expanded, y1_expanded), (x1_expanded + corner_length, y1_expanded), color, thickness + 2)
    cv2.line(frame, (x1_expanded, y1_expanded), (x1_expanded, y1_expanded + corner_length), color, thickness + 2)
    
    cv2.line(frame, (x2_expanded, y1_expanded), (x2_expanded - corner_length, y1_expanded), color, thickness + 2)
    cv2.line(frame, (x2_expanded, y1_expanded), (x2_expanded, y1_expanded + corner_length), color, thickness + 2)
    
    cv2.line(frame, (x1_expanded, y2_expanded), (x1_expanded + corner_length, y2_expanded), color, thickness + 2)
    cv2.line(frame, (x1_expanded, y2_expanded), (x1_expanded, y2_expanded - corner_length), color, thickness + 2)
    
    cv2.line(frame, (x2_expanded, y2_expanded), (x2_expanded - corner_length, y2_expanded), color, thickness + 2)
    cv2.line(frame, (x2_expanded, y2_expanded), (x2_expanded, y2_expanded - corner_length), color, thickness + 2)
    
    
    name_text = f"{face['name']} - {box_label}"
    name_bg_size = cv2.getTextSize(name_text, cv2.FONT_HERSHEY_SIMPLEX, 0.7, 2)[0]
    
    
    bg_y1 = y1_expanded - 40
    bg_y2 = y1_expanded - 5
    cv2.rectangle(frame, (x1_expanded, bg_y1), (x1_expanded + name_bg_size[0] + 15, bg_y2), color, -1)
    
    
    cv2.putText(frame, name_text, (x1_expanded + 7, y1_expanded - 15), 
               cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
    
   
    y_offset = y2_expanded + 25
    line_height = 22
    
    status_items = [
        f"Face: {'OK' if results['face_present'] else 'MISSING'}",
        f"Gaze: {results['gaze_direction']}",
        f"Mouth: {'Move' if results['mouth_moving'] else 'Still'}"
    ]
    
    for item in status_items:
        text_color = (0, 255, 0) if 'OK' in item or 'Still' in item or 'Center' in item else (0, 165, 255)
        if violation_active:
            text_color = (0, 0, 255)  
        
        cv2.putText(frame, item, (x1_expanded, y_offset), 
                   cv2.FONT_HERSHEY_SIMPLEX, 0.5, text_color, 2)
        y_offset += line_height
    
    
    if violation_type:
        alert_text = f"ALERT: {violation_type}"
        alert_size = cv2.getTextSize(alert_text, cv2.FONT_HERSHEY_SIMPLEX, 0.7, 2)[0]
        
        
        cv2.rectangle(frame, (x1_expanded - 2, y_offset - 20), 
                     (x1_expanded + alert_size[0] + 5, y_offset + 5), (0, 0, 255), -1)
        
        
        cv2.putText(frame, alert_text, (x1_expanded, y_offset), 
                   cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)


def main():
    config = load_config()
    
    alert_logger = AlertLogger(config)
    alert_system = AlertSystem(config)
    violation_capturer = ViolationCapturer(config)
    report_generator = ReportGenerator(config)
    
    
    auto_tracker = AutoMultiStudentTracker(config, num_students=4)
    
    
    active_violations = {} 
    
    exam_info = {
        'exam': 'Final Examination',
        'course': 'Computer Science 101',
        'date': datetime.now().strftime("%Y-%m-%d")
    }
    
    
    students_detectors = {}
    students_violations = {}
    
    video_recorder = VideoRecorder(config)
    screen_recorder = ScreenRecorder(config)
    
    audio_monitor = AudioMonitor(config)
    audio_monitor.alert_system = alert_system
    audio_monitor.alert_logger = alert_logger
    
    if config.get('detection', {}).get('audio_monitoring', False):
        audio_monitor.start()
    
    
    current_detected_faces = []
    
    try:
        if config.get('screen', {}).get('recording', False):
            screen_recorder.start_recording()
        
        video_recorder.start_recording()
        
        cap = cv2.VideoCapture(config['video']['source'])
        cap.set(cv2.CAP_PROP_FRAME_WIDTH, config['video']['resolution'][0])
        cap.set(cv2.CAP_PROP_FRAME_HEIGHT, config['video']['resolution'][1])
        
        print("=" * 70)
        print("🎓 AUTO MULTI-STUDENT FACE TRACKING SYSTEM")
        print("📹 High-accuracy face detection with duplicate filtering")
        print("🖱️  Optimized for smooth mouse interaction")
        print("=" * 70)
        
        frame_count = 0
        
        while True:
            ret, frame = cap.read()
            if not ret:
                break
            
            frame_count += 1
            display_frame = frame.copy()
            
            
            if frame_count % auto_tracker.detection_interval == 0:
                current_detected_faces = auto_tracker.detect_all_faces(frame)
                current_detected_faces = auto_tracker.assign_face_ids(current_detected_faces)
                
                
                if frame_count % 50 == 0:
                    print(f"Detected {len(current_detected_faces)} face(s)")
            
            
            current_time = datetime.now()
            expired_violations = []
            for face_id, violation_info in active_violations.items():
                if (current_time - violation_info['start_time']).total_seconds() > 5:
                    expired_violations.append(face_id)
            
            for face_id in expired_violations:
                del active_violations[face_id]
                print(f"✅ {face_id}: Violation cleared")
            
            
            for face in current_detected_faces:
                if 'id' not in face:
                    continue
                
                face_id = face['id']
                
                
                if face_id not in students_detectors:
                    students_detectors[face_id] = {
                        'face': FaceDetector(config),
                        'eyes': EyeTracker(config),
                        'mouth': MouthMonitor(config),
                        'multi_face': MultiFaceDetector(config),
                        'objects': ObjectDetector(config)
                    }
                    students_violations[face_id] = []
                    
                    for detector in students_detectors[face_id].values():
                        if hasattr(detector, 'set_alert_logger'):
                            detector.set_alert_logger(alert_logger)
                    
                    print(f"✅ Initialized tracking for {face['name']}")
                
                
                try:
                    face_region = extract_face_region(frame, face['box'])
                    
                    if face_region.size == 0:
                        continue
                    
                    
                    detectors = students_detectors[face_id]
                    
                    results = {
                        'face_present': True,  
                        'gaze_direction': 'Center',
                        'eye_ratio': 0.3,
                        'mouth_moving': False,
                        'multiple_faces': False,
                        'objects_detected': False,
                        'timestamp': datetime.now().strftime("%Y-%m-%d %H:%M:%S")
                    }
                    
                    
                    try:
                        gaze, eye_ratio, is_gazing_away = detectors['eyes'].track_eyes(face_region)
                        results['gaze_direction'] = gaze
                        results['eye_ratio'] = eye_ratio
                        results['gazing_away'] = is_gazing_away  
                    except:
                        results['gazing_away'] = False
                        pass
                    
                    
                    try:
                        results['mouth_moving'] = detectors['mouth'].monitor_mouth(face_region)
                    except:
                        pass
                    
                    
                    if frame_count % 10 == 0:
                        try:
                            results['objects_detected'] = detectors['objects'].detect_objects(face_region)
                        except:
                            pass
                    
                    
                    if len(current_detected_faces) > 4:
                        results['multiple_faces'] = True
                    
                    
                    violation_type = None
                    
                    if frame_count % 10 == 0:
                        if results['multiple_faces']:
                            violation_type = "TOO_MANY_FACES"
                        elif results['objects_detected']:
                            violation_type = "OBJECT_DETECTED"
                        elif results.get('gazing_away', False):  
                            violation_type = "GAZE_AWAY"
                        elif results['mouth_moving']:
                            violation_type = "MOUTH_MOVING"
                        
                        if violation_type:
                            timestamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")
                            
                            
                            active_violations[face_id] = {
                                'type': violation_type,
                                'start_time': datetime.now()
                            }
                            
                            try:
                                alert_system.speak_alert(violation_type)
                            except:
                                pass
                            
                            try:
                                violation_capturer.capture_violation(
                                    face_region,
                                    violation_type,
                                    f"{face_id}_{timestamp}"
                                )
                            except:
                                pass
                            
                            students_violations[face_id].append({
                                'type': violation_type,
                                'timestamp': timestamp,
                                'details': results
                            })
                            
                            print(f"⚠️  {face['name']}: {violation_type}")
                    
                    
                    violation_active = face_id in active_violations
                    if violation_active and not violation_type:
                        violation_type = active_violations[face_id]['type']
                    
                    
                    draw_face_info(display_frame, face, results, violation_type, violation_active)
                    
                except Exception as e:
                    print(f"Error processing {face_id}: {e}")
            
            
            status_color = (0, 255, 0) if len(current_detected_faces) <= 4 else (0, 0, 255)
            cv2.putText(display_frame, f"Students: {len(current_detected_faces)}", 
                       (10, 30), cv2.FONT_HERSHEY_SIMPLEX, 0.8, status_color, 2)
            
           
            cv2.putText(display_frame, datetime.now().strftime("%H:%M:%S"), 
                       (display_frame.shape[1] - 150, 30), 
                       cv2.FONT_HERSHEY_SIMPLEX, 0.7, (255, 255, 255), 2)
            
           
            if frame_count % 30 == 0:
                fps_text = f"Frame: {frame_count}"
                cv2.putText(display_frame, fps_text, (10, 60), 
                cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 0), 2)
            
            video_recorder.record_frame(display_frame)
            cv2.imshow('Auto Multi-Student Tracking - Press Q to Exit', display_frame)
            
            
            if cv2.waitKey(1) & 0xFF == ord('q'):
                break
        
    except Exception as e:
        print(f"Error: {e}")
        import traceback
        traceback.print_exc()
        
    finally:
        print("\n" + "=" * 70)
        print("📊 GENERATING REPORTS...")
        print("=" * 70)
        
        for face_id, violations in students_violations.items():
            tracked_info = auto_tracker.tracked_faces.get(face_id, {})
            student_name = tracked_info.get('name', face_id)
            
            print(f"\n{student_name} ({face_id}):")
            print(f"  Total Violations: {len(violations)}")
            
            if violations:
                violation_types = {}
                for v in violations:
                    v_type = v['type']
                    violation_types[v_type] = violation_types.get(v_type, 0) + 1
                
                for v_type, count in violation_types.items():
                    print(f"    - {v_type}: {count}")
            else:
                print(f"  ✅ No violations detected")
        
        try:
            if config.get('screen', {}).get('recording', False):
                screen_data = screen_recorder.stop_recording()
                print(f"\n📹 Screen: {screen_data['filename']}")
        except:
            pass
        
        try:
            video_data = video_recorder.stop_recording()
            print(f"📹 Webcam: {video_data['filename']}")
        except:
            pass
        
        try:
            if audio_monitor:
                audio_monitor.stop()
        except:
            pass
        
        if cap.isOpened():
            cap.release()
        cv2.destroyAllWindows()
        
        print("\n" + "=" * 70)
        print("✅ SESSION COMPLETED!")
        print("=" * 70)


if __name__ == '__main__':
    main()
    