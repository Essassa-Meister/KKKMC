import math
import bpy
from mathutils import Vector, Matrix, Quaternion, Euler


def reset_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))
    bpy.context.view_layer.update()


def set_bone_world_rotation(arm_obj, bone_name, target_world_rot_mat):
    """Orient a pose bone so its world matrix rotation matches target_world_rot_mat (3x3)."""
    pb = arm_obj.pose.bones[bone_name]
    cur_m = arm_obj.matrix_world @ pb.matrix
    head_w = cur_m.translation.copy()
    scale_w = cur_m.to_scale()
    new_m = Matrix.Translation(head_w) @ target_world_rot_mat.to_4x4() @ Matrix.Diagonal((scale_w.x, scale_w.y, scale_w.z, 1.0))
    pb.matrix = arm_obj.matrix_world.inverted() @ new_m
    bpy.context.view_layer.update()


def align_bone_world_y(arm_obj, bone_name, target_dir_world, hint_z_world=None):
    """Rotate bone in world space so its +Y axis points along target_dir_world, preserving roll smoothly."""
    pb = arm_obj.pose.bones[bone_name]
    cur_m = arm_obj.matrix_world @ pb.matrix
    cur_y = cur_m.to_3x3() @ Vector((0, 1, 0))
    cur_y.normalize()
    tgt_y = Vector(target_dir_world).normalized()
    dq = cur_y.rotation_difference(tgt_y)
    new_rot = dq.to_matrix() @ cur_m.to_3x3()

    if hint_z_world is not None:
        hz = Vector(hint_z_world)
        hz = hz - tgt_y * hz.dot(tgt_y)
        if hz.length > 1e-4:
            hz.normalize()
            x_axis = tgt_y.cross(hz)
            if x_axis.length > 1e-4:
                x_axis.normalize()
                z_axis = x_axis.cross(tgt_y).normalized()
                # Blender bone axes: X = right, Y = along bone, Z = front/normal
                new_rot = Matrix((
                    (x_axis.x, tgt_y.x, z_axis.x),
                    (x_axis.y, tgt_y.y, z_axis.y),
                    (x_axis.z, tgt_y.z, z_axis.z),
                ))

    set_bone_world_rotation(arm_obj, bone_name, new_rot)


def solve_two_bone_ik(arm_obj, upper_name, lower_name, target_world, pole_world):
    """
    Exact analytical 2-bone limb IK in Blender world space.
    Guarantees anatomical bending toward pole_world (knees bend forward -Y, elbows bend naturally out/down).
    """
    pb_u = arm_obj.pose.bones[upper_name]
    pb_l = arm_obj.pose.bones[lower_name]
    mw = arm_obj.matrix_world

    a = (mw @ pb_u.matrix).translation.copy()
    ab = pb_u.bone.length
    bc = pb_l.bone.length

    to_t = Vector(target_world) - a
    max_r = (ab + bc) * 0.994
    min_r = abs(ab - bc) + 0.02
    dist = max(min_r, min(max_r, to_t.length))
    dir_t = to_t.normalized() if to_t.length > 1e-5 else Vector((0, 0, -1))

    cos_a = max(-1.0, min(1.0, (ab * ab + dist * dist - bc * bc) / (2.0 * ab * dist)))
    sin_a = math.sqrt(max(0.0, 1.0 - cos_a * cos_a))

    pole_v = Vector(pole_world) - a
    pole_perp = pole_v - dir_t * pole_v.dot(dir_t)
    if pole_perp.length < 1e-4:
        pole_perp = dir_t.cross(Vector((1, 0, 0)))
        if pole_perp.length < 1e-4:
            pole_perp = dir_t.cross(Vector((0, 1, 0)))
    pole_perp.normalize()

    mid_dir = (dir_t * cos_a + pole_perp * sin_a).normalized()
    mid_pos = a + mid_dir * ab
    end_pos = a + dir_t * dist
    lower_dir = (end_pos - mid_pos).normalized()

    align_bone_world_y(arm_obj, upper_name, mid_dir, pole_perp)
    align_bone_world_y(arm_obj, lower_name, lower_dir, pole_perp)


def set_torso_angles(arm_obj, bone_name, pitch_deg, roll_deg, yaw_deg):
    """
    For vertical spine bones (+Z world == bone local +Y):
      pitch_deg: forward lean (+pitch = lean forward toward -Y) -> local X
      yaw_deg:   twist around vertical spine (+yaw = twist left) -> local Y
      roll_deg:  side tilt -> local Z
    """
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = Euler((math.radians(pitch_deg), math.radians(yaw_deg), math.radians(roll_deg)), 'YXZ').to_quaternion()


def set_local_euler(arm_obj, bone_name, rx_deg, ry_deg, rz_deg):
    pb = arm_obj.pose.bones[bone_name]
    pb.rotation_mode = 'QUATERNION'
    pb.rotation_quaternion = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), 'XYZ').to_quaternion()


def apply_samurai_pose(
    arm_obj,
    hips_pos=(0.0, 0.0, 0.88),
    hips_rot=(4.0, 0.0, -18.0),
    spine_rot=(8.0, 0.0, 10.0),
    chest_rot=(4.0, 0.0, 10.0),
    head_rot=(-10.0, 0.0, -2.0),
    foot_l=(0.17, -0.18, 0.08),
    foot_r=(-0.18, 0.16, 0.08),
    knee_pole_l=(0.24, -0.58, 0.45),
    knee_pole_r=(-0.26, -0.35, 0.45),
    right_hand_target=(-0.05, -0.36, 1.06),
    blade_dir=(0.16, -0.82, 0.55),
    blade_edge_hint=(0.0, -0.4, -0.9),
    two_handed=True,
    left_hand_target=None,
    elbow_pole_r=(-0.48, 0.12, 0.92),
    elbow_pole_l=(0.48, 0.05, 0.95),
    cloth_trail=(0.0, 0.0, 0.0),
    body_fall_euler=None,
):
    """
    Construct a biomechanically grounded, IK-solved martial-arts pose in Blender space:
      +Z = Up, -Y = Forward, +X = Left, -X = Right.
    """
    reset_pose(arm_obj)

    # 1. Pelvis / Hips world position & anatomical (pitch, roll, yaw) rotation
    pb_hips = arm_obj.pose.bones["Hips"]
    rest_hips = pb_hips.bone.head_local
    delta_world = Vector(hips_pos) - rest_hips
    # Convert world translation delta into Hips bone-local space!
    pb_hips.location = pb_hips.bone.matrix_local.to_3x3().inverted() @ delta_world
    if body_fall_euler is not None:
        set_torso_angles(arm_obj, "Hips", *body_fall_euler)
    else:
        set_torso_angles(arm_obj, "Hips", *hips_rot)

    set_torso_angles(arm_obj, "Spine", *spine_rot)
    set_torso_angles(arm_obj, "Chest", *chest_rot)
    set_torso_angles(arm_obj, "Neck", head_rot[0] * 0.4, head_rot[1] * 0.4, head_rot[2] * 0.4)
    set_torso_angles(arm_obj, "Head", head_rot[0] * 0.6, head_rot[1] * 0.6, head_rot[2] * 0.6)
    bpy.context.view_layer.update()

    # 2. Grounded Leg IK (feet planted firmly with anatomical forward knee bend!)
    if body_fall_euler is None:
        solve_two_bone_ik(arm_obj, "UpperLeg_L", "LowerLeg_L", foot_l, knee_pole_l)
        solve_two_bone_ik(arm_obj, "UpperLeg_R", "LowerLeg_R", foot_r, knee_pole_r)
        # Keep feet flat on courtyard stone (pointing roughly forward -Y)
        align_bone_world_y(arm_obj, "Foot_L", (0.14, -0.96, -0.22), (0.0, 0.0, 1.0))
        align_bone_world_y(arm_obj, "Foot_R", (-0.28, -0.92, -0.22), (0.0, 0.0, 1.0))
    else:
        set_local_euler(arm_obj, "UpperLeg_L", 16, 0, -10)
        set_local_euler(arm_obj, "LowerLeg_L", 35, 0, 0)
        set_local_euler(arm_obj, "UpperLeg_R", -12, 0, 12)
        set_local_euler(arm_obj, "LowerLeg_R", 28, 0, 0)

    # 3. Right Arm IK -> Hand_R -> Weapon_R
    solve_two_bone_ik(arm_obj, "UpperArm_R", "LowerArm_R", right_hand_target, elbow_pole_r)
    b_dir = Vector(blade_dir).normalized()
    # Spine of blade is +Z in Weapon_R bone space -> opposite of edge_hint!
    spine_hint = -Vector(blade_edge_hint).normalized()
    align_bone_world_y(arm_obj, "Hand_R", (b_dir * 0.5 + (Vector(right_hand_target) - (arm_obj.matrix_world @ arm_obj.pose.bones["LowerArm_R"].matrix).translation).normalized() * 0.5).normalized(), spine_hint)
    align_bone_world_y(arm_obj, "Weapon_R", b_dir, spine_hint)
    bpy.context.view_layer.update()

    # 4. Left Arm IK:
    #    If two_handed -> lock Hand_L directly onto rear grip point of Weapon_R's tsuka hilt!
    if two_handed:
        w_head = (arm_obj.matrix_world @ arm_obj.pose.bones["Weapon_R"].matrix).translation
        w_y = ((arm_obj.matrix_world @ arm_obj.pose.bones["Weapon_R"].matrix).to_3x3() @ Vector((0, 1, 0))).normalized()
        rear_grip = w_head - w_y * 0.145
        solve_two_bone_ik(arm_obj, "UpperArm_L", "LowerArm_L", rear_grip, elbow_pole_l)
        align_bone_world_y(arm_obj, "Hand_L", w_y, spine_hint)
    elif left_hand_target is not None:
        solve_two_bone_ik(arm_obj, "UpperArm_L", "LowerArm_L", left_hand_target, elbow_pole_l)
        align_bone_world_y(arm_obj, "Weapon_L", (-0.18, -0.82, 0.54), (0, 0, 1))

    # 5. Subtle baked secondary cloth/ponytail inertia trail (Unity spring bone adds real-time wind/velocity on top!)
    tx, ty, tz = cloth_trail
    for prefix in ("Coat_L", "Coat_R", "Coat_BL", "Coat_BR"):
        set_local_euler(arm_obj, f"{prefix}_1", ty * 0.45, tx * 0.35, tz * 0.2)
        set_local_euler(arm_obj, f"{prefix}_2", ty * 0.70, tx * 0.55, tz * 0.3)
        set_local_euler(arm_obj, f"{prefix}_3", ty * 0.85, tx * 0.65, tz * 0.3)
    for prefix in ("ObiTail_L", "ObiTail_R"):
        set_local_euler(arm_obj, f"{prefix}_1", ty * 0.55, tx * 0.45, 0)
        set_local_euler(arm_obj, f"{prefix}_2", ty * 0.80, tx * 0.65, 0)
    set_local_euler(arm_obj, "Ponytail_1", -ty * 0.35, tx * 0.4, 0)
    set_local_euler(arm_obj, "Ponytail_2", -ty * 0.55, tx * 0.55, 0)
    bpy.context.view_layer.update()


def keyframe_all_bones(arm_obj, frame):
    for pb in arm_obj.pose.bones:
        if pb.name == "Hips":
            pb.keyframe_insert(data_path="location", frame=frame)
        pb.keyframe_insert(data_path="rotation_quaternion", frame=frame)


def build_action(arm_obj, name, keyframes_fn_list):
    """Create a named Blender Action, keyframe all poses, and push to an NLA track for FBX export."""
    if arm_obj.animation_data is None:
        arm_obj.animation_data_create()

    action = bpy.data.actions.new(name=name)
    action.use_fake_user = True
    arm_obj.animation_data.action = action

    max_frame = 1
    for frame, kwargs in keyframes_fn_list:
        apply_samurai_pose(arm_obj, **kwargs)
        keyframe_all_bones(arm_obj, frame)
        if frame > max_frame:
            max_frame = frame

    # Push action to NLA strip so FBX exports every single clip cleanly
    track = arm_obj.animation_data.nla_tracks.new()
    track.name = name
    strip = track.strips.new(name, 1, action)
    strip.action_frame_start = 1
    strip.action_frame_end = max_frame
    arm_obj.animation_data.action = None
    return action


def create_all_animations(arm_obj):
    """Author all 17 grounded, IK-solved swordsmanship animations (30 FPS)."""
    bpy.context.scene.render.fps = 30
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode='POSE')

    # Reusable grounded Chudan-no-Kamae (Middle Guard) base pose
    chudan_a = dict(
        hips_pos=(0.0, 0.0, 0.87),
        hips_rot=(5, 0, -22),
        spine_rot=(8, 0, 12),
        chest_rot=(4, 0, 12),
        head_rot=(6, 0, -2),
        foot_l=(0.16, -0.22, 0.08),
        foot_r=(-0.18, 0.19, 0.08),
        knee_pole_l=(0.24, -0.62, 0.44),
        knee_pole_r=(-0.26, -0.32, 0.44),
        right_hand_target=(-0.03, -0.38, 1.07),
        blade_dir=(0.14, -0.84, 0.52),
        blade_edge_hint=(0.0, -0.45, -0.88),
        two_handed=True,
        cloth_trail=(2, 4, 0),
    )
    chudan_b = dict(chudan_a)
    chudan_b["hips_pos"] = (0.0, 0.0, 0.855)
    chudan_b["spine_rot"] = (10, 0, 12)
    chudan_b["right_hand_target"] = (-0.03, -0.39, 1.055)
    chudan_b["cloth_trail"] = (-3, 7, 0)

    # 1. Idle_Drawn (Looping chudan breathing stance)
    build_action(arm_obj, "Idle_Drawn", [
        (1, chudan_a),
        (20, chudan_b),
        (40, chudan_a),
    ])

    # 2. Idle_Sheathed (Calm Ronin stance: left hand near saya mouth, right relaxed at side)
    sheathed_a = dict(
        hips_pos=(0.0, 0.0, 0.90),
        hips_rot=(2, 0, -10),
        spine_rot=(5, 0, 6),
        chest_rot=(3, 0, 5),
        head_rot=(-6, 0, -1),
        foot_l=(0.14, -0.10, 0.08),
        foot_r=(-0.15, 0.10, 0.08),
        right_hand_target=(-0.23, -0.05, 0.89),
        blade_dir=(0.0, 0.6, -0.8),
        two_handed=False,
        left_hand_target=(0.18, -0.13, 0.98),
        elbow_pole_r=(-0.38, 0.14, 1.08),
        elbow_pole_l=(0.38, 0.14, 1.06),
        cloth_trail=(2, 3, 0),
    )
    sheathed_b = dict(sheathed_a)
    sheathed_b["hips_pos"] = (0.0, 0.0, 0.89)
    sheathed_b["spine_rot"] = (6.5, 0, 6)
    sheathed_b["cloth_trail"] = (-2, 5, 0)
    build_action(arm_obj, "Idle_Sheathed", [
        (1, sheathed_a),
        (20, sheathed_b),
        (40, sheathed_a),
    ])

    # 3. Walk_Forward (Grounded martial suriashi gliding walk, 24 frames loop)
    walk_1 = dict(chudan_a, hips_pos=(0.0, 0.0, 0.86), foot_l=(0.15, -0.32, 0.08), foot_r=(-0.16, 0.24, 0.11), right_hand_target=(-0.03, -0.38, 1.05), cloth_trail=(0, 12, 0))
    walk_2 = dict(chudan_a, hips_pos=(0.0, 0.0, 0.88), foot_l=(0.15, -0.04, 0.08), foot_r=(-0.16, -0.06, 0.14), right_hand_target=(-0.03, -0.39, 1.07), cloth_trail=(2, 14, 0))
    walk_3 = dict(chudan_a, hips_pos=(0.0, 0.0, 0.86), foot_l=(0.15, 0.24, 0.11),  foot_r=(-0.16, -0.32, 0.08), right_hand_target=(-0.03, -0.38, 1.05), cloth_trail=(-2, 12, 0))
    walk_4 = dict(chudan_a, hips_pos=(0.0, 0.0, 0.88), foot_l=(0.15, -0.06, 0.14), foot_r=(-0.16, -0.04, 0.08), right_hand_target=(-0.03, -0.39, 1.07), cloth_trail=(0, 14, 0))
    build_action(arm_obj, "Walk_Forward", [
        (1, walk_1), (7, walk_2), (13, walk_3), (19, walk_4), (25, walk_1),
    ])

    # 4. Run_Dash (Low leaning samurai sprint, blade swept safely back-right, 16 frames loop)
    run_base = dict(
        hips_pos=(0.0, 0.0, 0.80),
        hips_rot=(14, 0, -10),
        spine_rot=(18, 0, 8),
        chest_rot=(10, 0, 8),
        head_rot=(-26, 0, -4),
        right_hand_target=(-0.34, 0.12, 0.96),
        blade_dir=(-0.22, 0.94, 0.24),
        blade_edge_hint=(0.0, 0.2, -0.95),
        two_handed=False,
        left_hand_target=(0.24, -0.26, 1.06),
        elbow_pole_r=(-0.48, 0.26, 1.06),
        elbow_pole_l=(0.45, 0.16, 1.04),
        cloth_trail=(0, 32, 0),
    )
    run_1 = dict(run_base, foot_l=(0.15, -0.44, 0.09), foot_r=(-0.16, 0.38, 0.24), knee_pole_l=(0.18, -0.78, 0.42), knee_pole_r=(-0.18, -0.10, 0.40))
    run_2 = dict(run_base, hips_pos=(0.0, 0.0, 0.84), foot_l=(0.15, 0.02, 0.10), foot_r=(-0.16, -0.12, 0.28), left_hand_target=(0.26, 0.14, 1.02))
    run_3 = dict(run_base, foot_l=(0.15, 0.38, 0.24), foot_r=(-0.16, -0.44, 0.09), knee_pole_l=(0.18, -0.10, 0.40), knee_pole_r=(-0.18, -0.78, 0.42), left_hand_target=(0.26, 0.22, 0.98))
    run_4 = dict(run_base, hips_pos=(0.0, 0.0, 0.84), foot_l=(0.15, -0.12, 0.28), foot_r=(-0.16, 0.02, 0.10), left_hand_target=(0.24, -0.12, 1.04))
    build_action(arm_obj, "Run_Dash", [
        (1, run_1), (5, run_2), (9, run_3), (13, run_4), (17, run_1),
    ])

    # 5. Slash_Combo1 (Right-to-Left diagonal Kesagiri — hips lead, crisp cut, weighted follow-through)
    c1_wind = dict(
        hips_pos=(0.0, 0.04, 0.84),
        hips_rot=(6, 0, -34),
        spine_rot=(8, 0, -20),
        chest_rot=(4, 0, -14),
        head_rot=(-8, 0, 56),
        foot_l=(0.16, -0.22, 0.08),
        foot_r=(-0.22, 0.26, 0.08),
        right_hand_target=(-0.34, -0.18, 1.38),
        blade_dir=(-0.36, 0.52, 0.77),
        blade_edge_hint=(-0.65, -0.72, -0.20),
        two_handed=True,
        elbow_pole_r=(-0.62, 0.18, 1.24),
        elbow_pole_l=(0.26, -0.35, 1.20),
        cloth_trail=(22, 12, 0),
    )
    c1_mid = dict(
        hips_pos=(0.0, -0.06, 0.81),
        hips_rot=(12, 0, 14),
        spine_rot=(14, 0, 16),
        chest_rot=(6, 0, 14),
        head_rot=(-14, 0, -28),
        foot_l=(0.20, -0.34, 0.08),
        foot_r=(-0.22, 0.24, 0.08),
        right_hand_target=(-0.02, -0.48, 1.12),
        blade_dir=(0.40, -0.88, 0.24),
        blade_edge_hint=(0.82, -0.25, -0.50),
        two_handed=True,
        elbow_pole_r=(-0.48, -0.06, 0.96),
        elbow_pole_l=(0.46, -0.10, 0.96),
        cloth_trail=(-26, 20, 0),
    )
    c1_end = dict(
        hips_pos=(0.0, -0.08, 0.82),
        hips_rot=(12, 0, 32),
        spine_rot=(14, 0, 22),
        chest_rot=(6, 0, 14),
        head_rot=(-12, 0, -54),
        foot_l=(0.20, -0.34, 0.08),
        foot_r=(-0.22, 0.24, 0.08),
        right_hand_target=(0.30, -0.24, 0.86),
        blade_dir=(0.86, -0.22, -0.46),
        blade_edge_hint=(0.42, 0.25, -0.86),
        two_handed=True,
        elbow_pole_r=(-0.22, -0.38, 0.94),
        elbow_pole_l=(0.56, 0.14, 0.92),
        cloth_trail=(-32, 16, 0),
    )
    build_action(arm_obj, "Slash_Combo1", [
        (1, chudan_a),
        (7, c1_wind),
        (11, c1_mid),
        (15, c1_end),
        (23, c1_end),
        (29, chudan_a),
    ])

    # 6. Slash_Combo2 (Left-to-Right rising Gyaku-Kesa return slash — flows straight out of Combo1!)
    c2_wind = dict(
        hips_pos=(0.0, 0.02, 0.82),
        hips_rot=(10, 0, 34),
        spine_rot=(12, 0, 24),
        chest_rot=(6, 0, 14),
        head_rot=(-10, 0, -58),
        foot_l=(0.20, -0.30, 0.08),
        foot_r=(-0.20, 0.24, 0.08),
        right_hand_target=(0.32, -0.22, 0.90),
        blade_dir=(0.76, 0.35, -0.54),
        blade_edge_hint=(-0.60, -0.75, 0.25),
        two_handed=True,
        elbow_pole_r=(-0.18, -0.40, 0.96),
        elbow_pole_l=(0.58, 0.18, 0.94),
        cloth_trail=(-24, 10, 0),
    )
    c2_mid = dict(
        hips_pos=(0.0, -0.06, 0.83),
        hips_rot=(10, 0, -14),
        spine_rot=(12, 0, -14),
        chest_rot=(5, 0, -12),
        head_rot=(-12, 0, 28),
        foot_l=(0.18, -0.24, 0.08),
        foot_r=(-0.22, -0.34, 0.08),
        right_hand_target=(0.02, -0.48, 1.16),
        blade_dir=(-0.45, -0.84, 0.30),
        blade_edge_hint=(-0.82, -0.35, 0.45),
        two_handed=True,
        elbow_pole_r=(-0.48, -0.06, 1.00),
        elbow_pole_l=(0.48, -0.08, 1.00),
        cloth_trail=(28, 22, 0),
    )
    c2_end = dict(
        hips_pos=(0.0, -0.08, 0.85),
        hips_rot=(8, 0, -34),
        spine_rot=(10, 0, -22),
        chest_rot=(4, 0, -14),
        head_rot=(-10, 0, 56),
        foot_l=(0.18, 0.22, 0.08),
        foot_r=(-0.22, -0.34, 0.08),
        right_hand_target=(-0.34, -0.20, 1.32),
        blade_dir=(-0.82, -0.20, 0.54),
        blade_edge_hint=(-0.42, 0.25, 0.86),
        two_handed=True,
        elbow_pole_r=(-0.60, 0.16, 1.14),
        elbow_pole_l=(0.24, -0.36, 1.14),
        cloth_trail=(30, 16, 0),
    )
    build_action(arm_obj, "Slash_Combo2", [
        (1, c1_end),
        (6, c2_wind),
        (10, c2_mid),
        (14, c2_end),
        (21, c2_end),
        (27, chudan_a),
    ])

    # 7. Slash_Combo3 (High Jodan overhead Kabutowari finisher!)
    c3_wind = dict(
        hips_pos=(0.0, 0.05, 0.90),
        hips_rot=(-6, 0, -10),
        spine_rot=(-12, 0, 6),
        chest_rot=(-8, 0, 4),
        head_rot=(16, 0, 0),
        foot_l=(0.16, -0.20, 0.08),
        foot_r=(-0.18, 0.24, 0.08),
        right_hand_target=(0.0, -0.14, 1.72),
        blade_dir=(0.0, 0.72, 0.69),
        blade_edge_hint=(0.0, -0.70, 0.70),
        two_handed=True,
        elbow_pole_r=(-0.38, -0.38, 1.48),
        elbow_pole_l=(0.38, -0.38, 1.48),
        cloth_trail=(0, -12, 0),
    )
    c3_cut = dict(
        hips_pos=(0.0, -0.12, 0.78),
        hips_rot=(18, 0, -8),
        spine_rot=(22, 0, 6),
        chest_rot=(12, 0, 4),
        head_rot=(-34, 0, 0),
        foot_l=(0.20, -0.42, 0.08),
        foot_r=(-0.20, 0.30, 0.08),
        right_hand_target=(-0.02, -0.46, 0.86),
        blade_dir=(0.04, -0.86, -0.50),
        blade_edge_hint=(0.0, -0.48, -0.86),
        two_handed=True,
        elbow_pole_r=(-0.44, -0.12, 0.96),
        elbow_pole_l=(0.44, -0.12, 0.96),
        cloth_trail=(0, 34, 0),
    )
    build_action(arm_obj, "Slash_Combo3", [
        (1, chudan_a),
        (9, c3_wind),
        (14, c3_cut),
        (24, c3_cut),
        (34, chudan_a),
    ])

    # 8. Thrust (Coiled hip draw-back -> explosive straight Tsuki lunge!)
    th_wind = dict(
        hips_pos=(0.0, 0.06, 0.83),
        hips_rot=(8, 0, -32),
        spine_rot=(8, 0, -16),
        chest_rot=(4, 0, -10),
        head_rot=(-10, 0, 48),
        foot_l=(0.16, -0.22, 0.08),
        foot_r=(-0.20, 0.28, 0.08),
        right_hand_target=(-0.24, 0.08, 0.98),
        blade_dir=(0.04, -0.99, 0.08),
        blade_edge_hint=(0.0, -0.08, -0.99),
        two_handed=True,
        elbow_pole_r=(-0.46, 0.32, 1.02),
        elbow_pole_l=(0.34, -0.16, 1.00),
        cloth_trail=(14, -8, 0),
    )
    th_lunge = dict(
        hips_pos=(0.0, -0.16, 0.77),
        hips_rot=(18, 0, 14),
        spine_rot=(18, 0, 12),
        chest_rot=(8, 0, 8),
        head_rot=(-28, 0, -24),
        foot_l=(0.18, -0.46, 0.08),
        foot_r=(-0.20, 0.34, 0.08),
        right_hand_target=(-0.02, -0.56, 1.04),
        blade_dir=(0.0, -1.0, 0.02),
        blade_edge_hint=(0.0, 0.0, -1.0),
        two_handed=True,
        elbow_pole_r=(-0.38, -0.10, 0.98),
        elbow_pole_l=(0.38, -0.12, 0.98),
        cloth_trail=(-12, 30, 0),
    )
    build_action(arm_obj, "Thrust", [
        (1, chudan_a),
        (8, th_wind),
        (13, th_lunge),
        (21, th_lunge),
        (28, chudan_a),
    ])

    # 9. Guard (Braced angled blade parry stance, looping)
    guard_a = dict(
        hips_pos=(0.0, 0.02, 0.83),
        hips_rot=(8, 0, -24),
        spine_rot=(10, 0, 14),
        chest_rot=(4, 0, 12),
        head_rot=(-12, 0, -4),
        foot_l=(0.20, -0.26, 0.08),
        foot_r=(-0.22, 0.24, 0.08),
        right_hand_target=(-0.18, -0.34, 1.24),
        blade_dir=(0.76, -0.24, 0.60),
        blade_edge_hint=(-0.30, -0.90, 0.28),
        two_handed=True,
        elbow_pole_r=(-0.48, -0.06, 1.06),
        elbow_pole_l=(0.38, -0.22, 1.08),
        cloth_trail=(4, 6, 0),
    )
    guard_b = dict(guard_a, hips_pos=(0.0, 0.02, 0.82), cloth_trail=(-3, 8, 0))
    build_action(arm_obj, "Guard", [
        (1, guard_a), (16, guard_b), (32, guard_a),
    ])

    # 10. Sheathe (Authentic Noto sheathing sweep: left hand guides koiguchi, right draws blade back)
    sh_mid = dict(
        hips_pos=(0.0, 0.0, 0.88),
        hips_rot=(4, 0, 16),
        spine_rot=(8, 0, 14),
        chest_rot=(4, 0, 10),
        head_rot=(-10, 0, -26),
        foot_l=(0.15, -0.14, 0.08),
        foot_r=(-0.16, 0.14, 0.08),
        right_hand_target=(0.08, -0.32, 1.12),
        blade_dir=(0.26, 0.72, -0.64),
        blade_edge_hint=(0.0, -0.5, -0.8),
        two_handed=False,
        left_hand_target=(0.19, -0.12, 0.98),
        elbow_pole_r=(-0.36, -0.22, 1.12),
        elbow_pole_l=(0.42, 0.08, 1.04),
        cloth_trail=(8, 6, 0),
    )
    build_action(arm_obj, "Sheathe", [
        (1, chudan_a),
        (12, sh_mid),
        (24, sheathed_a),
    ])

    # 11. Iai_Stance (Deep crouched Iaido coil — hand poised on hip hilt!)
    iai_a = dict(
        hips_pos=(0.0, 0.04, 0.70),
        hips_rot=(14, 0, -34),
        spine_rot=(22, 0, -10),
        chest_rot=(10, 0, -8),
        head_rot=(-32, 0, 46),
        foot_l=(0.24, -0.32, 0.08),
        foot_r=(-0.26, 0.30, 0.08),
        knee_pole_l=(0.30, -0.78, 0.38),
        knee_pole_r=(-0.30, -0.20, 0.38),
        right_hand_target=(0.14, -0.20, 0.86),
        blade_dir=(0.12, 0.78, -0.60),
        two_handed=False,
        left_hand_target=(0.22, -0.14, 0.84),
        elbow_pole_r=(-0.24, -0.28, 0.96),
        elbow_pole_l=(0.48, 0.14, 0.92),
        cloth_trail=(6, 10, 0),
    )
    iai_b = dict(iai_a, hips_pos=(0.0, 0.04, 0.69), cloth_trail=(-4, 12, 0))
    build_action(arm_obj, "Iai_Stance", [
        (1, iai_a), (18, iai_b), (36, iai_a),
    ])

    # 12. Iai_Counter (Blinding flash battoujutsu draw-slash + heavy committed follow-through!)
    iai_flash = dict(
        hips_pos=(0.0, -0.18, 0.74),
        hips_rot=(16, 0, 38),
        spine_rot=(18, 0, 26),
        chest_rot=(8, 0, 18),
        head_rot=(-26, 0, -64),
        foot_l=(0.22, -0.44, 0.08),
        foot_r=(-0.24, 0.34, 0.08),
        right_hand_target=(-0.38, -0.18, 1.04),
        blade_dir=(-0.92, -0.32, 0.20),
        blade_edge_hint=(-0.32, 0.92, 0.15),
        two_handed=False,
        left_hand_target=(0.28, 0.12, 0.92),
        elbow_pole_r=(-0.56, 0.14, 1.06),
        elbow_pole_l=(0.52, 0.22, 0.96),
        cloth_trail=(-38, 34, 0),
    )
    build_action(arm_obj, "Iai_Counter", [
        (1, iai_a),
        (5, iai_flash),
        (24, iai_flash),
        (36, chudan_a),
    ])

    # 13. Kick (Snappy braced front Mae-Geri push kick!)
    kick_chamber = dict(
        chudan_a,
        hips_pos=(0.0, 0.02, 0.88),
        hips_rot=(-8, 0, -14),
        spine_rot=(-10, 0, 10),
        foot_l=(0.14, -0.06, 0.08),
        foot_r=(-0.14, -0.30, 0.56),
        knee_pole_r=(-0.16, -0.68, 0.86),
        cloth_trail=(0, -10, 0),
    )
    kick_ext = dict(
        chudan_a,
        hips_pos=(0.0, -0.04, 0.86),
        hips_rot=(-16, 0, -12),
        spine_rot=(-14, 0, 10),
        head_rot=(22, 0, 0),
        foot_l=(0.14, -0.04, 0.08),
        foot_r=(-0.12, -0.76, 0.88),
        knee_pole_r=(-0.14, -0.82, 1.02),
        right_hand_target=(-0.18, -0.26, 1.12),
        cloth_trail=(0, 22, 0),
    )
    build_action(arm_obj, "Kick", [
        (1, chudan_a),
        (5, kick_chamber),
        (9, kick_ext),
        (14, kick_ext),
        (21, chudan_a),
    ])

    # 14. Jujutsu (One-handed open left palm-thrust / grapple break!)
    juju_pose = dict(
        hips_pos=(0.0, -0.10, 0.80),
        hips_rot=(14, 0, -28),
        spine_rot=(16, 0, -18),
        chest_rot=(8, 0, -14),
        head_rot=(-22, 0, 46),
        foot_l=(0.18, -0.38, 0.08),
        foot_r=(-0.22, 0.28, 0.08),
        right_hand_target=(-0.38, 0.16, 1.04),
        blade_dir=(-0.55, 0.78, 0.28),
        two_handed=False,
        left_hand_target=(0.06, -0.56, 1.18),
        elbow_pole_r=(-0.56, 0.24, 1.04),
        elbow_pole_l=(0.38, -0.14, 1.02),
        cloth_trail=(20, 26, 0),
    )
    build_action(arm_obj, "Jujutsu", [
        (1, chudan_a),
        (6, juju_pose),
        (15, juju_pose),
        (24, chudan_a),
    ])

    # 15. HitStun (Weighted stagger recoil)
    hit_p = dict(
        chudan_a,
        hips_pos=(0.0, 0.08, 0.85),
        hips_rot=(-12, 0, 14),
        spine_rot=(-16, 0, 12),
        chest_rot=(-10, 0, 8),
        head_rot=(-16, 0, -20),
        right_hand_target=(-0.24, -0.26, 1.18),
        blade_dir=(0.45, -0.50, 0.74),
        cloth_trail=(-16, -18, 0),
    )
    build_action(arm_obj, "HitStun", [
        (1, chudan_a), (5, hit_p), (13, hit_p), (20, chudan_a),
    ])

    # 16. GuardBreak (Wide-open posture collapse)
    gb_p = dict(
        hips_pos=(0.0, 0.10, 0.79),
        hips_rot=(16, 0, 18),
        spine_rot=(20, 0, 16),
        chest_rot=(12, 0, 10),
        head_rot=(14, 0, -22),
        foot_l=(0.24, -0.22, 0.08),
        foot_r=(-0.26, 0.26, 0.08),
        right_hand_target=(-0.44, -0.10, 0.94),
        blade_dir=(-0.78, -0.20, -0.58),
        two_handed=False,
        left_hand_target=(0.42, -0.12, 0.98),
        elbow_pole_r=(-0.54, 0.18, 1.04),
        elbow_pole_l=(0.54, 0.18, 1.04),
        cloth_trail=(-20, -22, 0),
    )
    build_action(arm_obj, "GuardBreak", [
        (1, guard_a), (7, gb_p), (28, gb_p), (38, chudan_a),
    ])

    # 17. Death (Dramatic knee-buckling fall to stone courtyard)
    d_kneel = dict(
        hips_pos=(0.0, 0.06, 0.56),
        hips_rot=(24, 0, 10),
        spine_rot=(26, 0, 8),
        chest_rot=(14, 0, 6),
        head_rot=(26, 0, -10),
        foot_l=(0.16, 0.18, 0.08),
        foot_r=(-0.18, 0.22, 0.08),
        knee_pole_l=(0.18, -0.30, 0.12),
        knee_pole_r=(-0.20, -0.28, 0.12),
        right_hand_target=(-0.34, -0.18, 0.62),
        blade_dir=(-0.6, -0.4, -0.68),
        two_handed=False,
        left_hand_target=(0.28, -0.20, 0.60),
        cloth_trail=(0, -12, 0),
    )
    d_fall = dict(
        hips_pos=(0.0, 0.36, 0.16),
        body_fall_euler=(-84, 8, 14),
        spine_rot=(10, 0, 8),
        chest_rot=(6, 0, 4),
        head_rot=(-10, 0, 16),
        right_hand_target=(-0.44, 0.30, 0.16),
        blade_dir=(-0.82, 0.52, -0.10),
        two_handed=False,
        left_hand_target=(0.36, 0.24, 0.18),
        cloth_trail=(0, -20, 0),
    )
    build_action(arm_obj, "Death", [
        (1, hit_p), (12, d_kneel), (24, d_fall), (32, d_fall),
    ])

    # Reset to clean Chudan pose for default view & switch back to OBJECT mode
    apply_samurai_pose(arm_obj, **chudan_a)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(f"[SamuraiAnimGen] Baked {len(arm_obj.animation_data.nla_tracks)} NLA animation clips")
