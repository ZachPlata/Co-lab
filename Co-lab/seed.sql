USE `db_colab`;

-- ============================================================================
-- Co-LAB Dummy Data Seed Script
-- 4 Verified UE Student Accounts | 5 Skills Each (20 total) | 2-3 Listings Each (11 total)
-- Safe to run on top of existing db_colab data (uses email lookups, no hardcoded IDs)
-- ============================================================================

-- 1. INSERT 4 DUMMY STUDENT ACCOUNTS
INSERT IGNORE INTO `tbl_users`
    (`FullName`, `Email`, `Password`, `Role`, `StudentNumber`, `College`, `SecurityQuestion`, `SecurityAnswer`, `is_verified`, `VerificationStatus`)
VALUES
('Sofia Mendoza', 'mendoza.sofia@ue.edu.ph', 'PBKDF2$100000$ucOSAm/WQFv5Gr5Ghp7Dgg==$cQKQ91265CExMgrPEa4ZKP940M1oazfibPCPfVgOvmk=', 'Student', '20230101101', 'College of Computer Studies and Systems (CCSS)', 'What was the name of your first pet?', 'mochi', 1, 'Verified'),
('Camille Bautista', 'bautista.camille@ue.edu.ph', 'PBKDF2$100000$5wNbEov6rIlPU9DHmBzZsQ==$LKSX50NZNzPnIzwgb0qPWlxSKXG4hLIErX1FD1kz9wo=', 'Student', '20230107823', 'College of Fine Arts, Architecture and Design (CFAD)', 'What was the name of your first pet?', 'luna', 1, 'Verified'),
('Marco Dela Cruz', 'delacruz.marco@ue.edu.ph', 'PBKDF2$100000$zXoPQs93nmoHId1ltYoX6Q==$KXfuep0SGIYq7ulv1iOF4gTz4UHh5jUygCmmNVpVAE0=', 'Student', '20220109234', 'College of Business Administration (CBA)', 'What was the name of your first pet?', 'max', 1, 'Verified'),
('Daniel Torres', 'torres.daniel@ue.edu.ph', 'PBKDF2$100000$9rElsOVS+bBw64vfng9n8w==$N+DWAuOqYm0/3yZLK6T0JTanUhVcW0TeMT4YYRAub5U=', 'Student', '20230103678', 'College of Engineering (CEng)', 'What was the name of your first pet?', 'toby', 1, 'Verified');

-- Capture UserIds into session variables
SELECT `UserId` INTO @u1 FROM `tbl_users` WHERE `Email` = 'mendoza.sofia@ue.edu.ph';
SELECT `UserId` INTO @u2 FROM `tbl_users` WHERE `Email` = 'bautista.camille@ue.edu.ph';
SELECT `UserId` INTO @u3 FROM `tbl_users` WHERE `Email` = 'delacruz.marco@ue.edu.ph';
SELECT `UserId` INTO @u4 FROM `tbl_users` WHERE `Email` = 'torres.daniel@ue.edu.ph';

-- 2. INSERT 5 SKILLS PER ACCOUNT INTO tbl_user_skills (20 TOTAL)
INSERT INTO `tbl_user_skills` (`UserId`, `SkillName`, `Category`, `ProficiencyLevel`) VALUES
-- Account 1: Sofia Mendoza (CCSS)
(@u1, 'Python Programming', 'Computer Science & IT', 'Expert'),
(@u1, 'Data Structures & Algorithms', 'Computer Science & IT', 'Advanced'),
(@u1, 'Git & GitHub Workflows', 'Computer Science & IT', 'Advanced'),
(@u1, 'Technical Documentation Writing', 'Language & Writing', 'Intermediate'),
(@u1, 'UI Wireframing', 'Graphic & Visual Design', 'Beginner'),

-- Account 2: Camille Bautista (CFAD)
(@u2, 'Adobe Photoshop Editing', 'Graphic & Visual Design', 'Expert'),
(@u2, 'Adobe Illustrator Vector Art', 'Graphic & Visual Design', 'Advanced'),
(@u2, 'Brand Identity & Logo Design', 'Graphic & Visual Design', 'Advanced'),
(@u2, 'Digital Portrait Illustration', 'Music & Arts', 'Intermediate'),
(@u2, 'Motion Graphics Basics', 'Video Editing & Multimedia', 'Beginner'),

-- Account 3: Marco Dela Cruz (CBA)
(@u3, 'Financial Accounting Fundamentals', 'Business & Marketing', 'Expert'),
(@u3, 'Microsoft Excel & Pivot Tables', 'Business & Marketing', 'Advanced'),
(@u3, 'Business Pitch Deck Coaching', 'Business & Marketing', 'Advanced'),
(@u3, 'Social Media Marketing Strategy', 'Business & Marketing', 'Intermediate'),
(@u3, 'Public Speaking & Presentation', 'Language & Writing', 'Intermediate'),

-- Account 4: Daniel Torres (CEng)
(@u4, 'Differential & Integral Calculus', 'Engineering & Math', 'Expert'),
(@u4, 'Linear Algebra & Matrices', 'Engineering & Math', 'Advanced'),
(@u4, 'Physics 1 & 2 Problem Solving', 'Engineering & Math', 'Advanced'),
(@u4, 'C++ Competitive Programming', 'Computer Science & IT', 'Intermediate'),
(@u4, 'LaTeX Academic Formatting', 'Language & Writing', 'Intermediate');

-- 3. INSERT 2-3 LISTINGS PER ACCOUNT INTO tbl_skills (11 TOTAL)
INSERT INTO `tbl_skills`
    (`UserId`, `UserSkillId`, `SkillTitle`, `Category`, `Description`, `OfferedBy`, `DesiredSkill`, `DeliveryMode`, `Location`, `Status`)
VALUES
-- Sofia Mendoza (3 listings)
(@u1, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u1 AND SkillName='Python Programming' LIMIT 1),
 'Python Fundamentals & Scripting Coaching', 'Computer Science & IT',
 'Hands-on tutoring for Python basics, functions, file handling, and writing clean scripts for beginner CS students.',
 'Sofia Mendoza', 'Adobe Photoshop Basics', 'Online', 'Discord / Google Meet', 'Active'),
(@u1, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u1 AND SkillName='Data Structures & Algorithms' LIMIT 1),
 'Data Structures & Recursion Study Sessions', 'Computer Science & IT',
 'Walkthroughs on linked lists, stacks, queues, trees, and Big-O analysis to prepare for coding exams.',
 'Sofia Mendoza', 'Calculus Tutoring', 'Face-to-Face', 'UE Main Library', 'Active'),
(@u1, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u1 AND SkillName='Git & GitHub Workflows' LIMIT 1),
 'Git, Branching & Team Collaboration Workshop', 'Computer Science & IT',
 'Learn how to manage branches, pull requests, and resolve merge conflicts smoothly for capstone teams.',
 'Sofia Mendoza', 'Video Editing Basics', 'Online', 'Google Meet', 'Active'),

-- Camille Bautista (3 listings)
(@u2, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u2 AND SkillName='Adobe Photoshop Editing' LIMIT 1),
 'Photoshop Photo Retouching & Poster Layout', 'Graphic & Visual Design',
 'Learn masking, color correction, typography hierarchy, and non-destructive editing workflows.',
 'Camille Bautista', 'React Web Development', 'Online', 'Discord', 'Active'),
(@u2, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u2 AND SkillName='Adobe Illustrator Vector Art' LIMIT 1),
 'Illustrator Pen Tool & Vector Illustration', 'Graphic & Visual Design',
 'Master bezier curves, flat vector icons, and clean print-ready graphics in Adobe Illustrator.',
 'Camille Bautista', 'Acoustic Guitar or Piano', 'Face-to-Face', 'UE Student Center', 'Active'),
(@u2, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u2 AND SkillName='Brand Identity & Logo Design' LIMIT 1),
 'Student Org Branding & Logo Critique', 'Graphic & Visual Design',
 'Mentoring on color palettes, moodboards, and cohesive branding kits for student projects.',
 'Camille Bautista', 'Public Speaking Coaching', 'Online', 'Zoom / Google Meet', 'Active'),

-- Marco Dela Cruz (2 listings)
(@u3, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u3 AND SkillName='Financial Accounting Fundamentals' LIMIT 1),
 'Basic Accounting & Financial Statements Review', 'Business & Marketing',
 'Clear review of journal entries, trial balances, income statements, and balance sheets.',
 'Marco Dela Cruz', 'Graphic Design Basics', 'Face-to-Face', 'UE Main Library', 'Active'),
(@u3, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u3 AND SkillName='Microsoft Excel & Pivot Tables' LIMIT 1),
 'Excel Formulas, VLOOKUP & Pivot Tables', 'Business & Marketing',
 'Practical spreadsheet training covering XLOOKUP, conditional formatting, charts, and pivot dashboards.',
 'Marco Dela Cruz', 'MySQL Basics', 'Online', 'MS Teams / Google Meet', 'Active'),

-- Daniel Torres (3 listings)
(@u4, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u4 AND SkillName='Differential & Integral Calculus' LIMIT 1),
 'Calculus 1 & 2 Exam Prep Sessions', 'Engineering & Math',
 'Step-by-step practice on limits, derivatives, integration techniques, and applications.',
 'Daniel Torres', 'Git & GitHub', 'Face-to-Face', 'Tan Yan Kee Bldg 3rd Flr', 'Active'),
(@u4, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u4 AND SkillName='Linear Algebra & Matrices' LIMIT 1),
 'Matrices, Determinants & Eigenvalues Coaching', 'Engineering & Math',
 'Visual and algebraic approaches to vector spaces, Gaussian elimination, and matrix transformations.',
 'Daniel Torres', 'English Proofreading', 'Online', 'Google Meet', 'Active'),
(@u4, (SELECT UserSkillId FROM tbl_user_skills WHERE UserId=@u4 AND SkillName='Physics 1 & 2 Problem Solving' LIMIT 1),
 'Kinematics, Dynamics & Electromagnetism Review', 'Engineering & Math',
 'Structured problem-solving drills for university physics quizzes and departmental exams.',
 'Daniel Torres', 'Open to any skill', 'Face-to-Face', 'UE Main Library', 'Active');
