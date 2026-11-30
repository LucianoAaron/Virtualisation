"""
Exporte le laboratoire Blender vers Unity (FBX optimisé pour Quest).

Le fichier .blend source n'est JAMAIS sauvegardé : les simplifications ne vivent
que le temps de l'export.

Usage :
  blender -b "New version Lab.blend" --python export_labo_unity.py -- <dossier_sortie> [--dry-run] [--sans-simplification]

  --dry-run : affiche le budget de triangles sans rien écrire.
  --sans-simplification : exporte la géométrie telle quelle (fichier déjà optimisé,
                          ex. "New version Lab - Quest.blend").
"""
import math
import os
import sys
import bmesh
import bpy
from mathutils import Matrix

# ---- Réglages -------------------------------------------------------------
BUDGET_TRIANGLES = 600_000   # budget des objets simplifiés en mode Collapse (hors objets traités en Planar)
TRIS_INTOUCHABLES = 1500     # les objets plus légers ne sont jamais simplifiés
RATIO_MIN = 0.03             # ne jamais descendre sous 3 % de la géométrie d'origine
DISTANCE_FUSION = 0.0001     # m : fusion des sommets superposés (modèles importés "éclatés")
SEUIL_DOUBLONS = 0.5         # si la fusion supprime plus de 50 % des sommets : faces empilées -> mode Planar
ANGLE_PLANAR = 5.0           # degrés : fusion des faces quasi coplanaires (architecture)
NOM_FBX = "NouveauLabo.fbx"
# ---------------------------------------------------------------------------

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
dry_run = "--dry-run" in args
sans_simplification = "--sans-simplification" in args
args = [a for a in args if not a.startswith("--")]
dossier_sortie = os.path.abspath(args[0]) if args else None


def aplatir_hierarchie():
    """
    Donne à chaque mesh sa transformation monde (rotation/échelle appliquées aux sommets),
    supprime les empties et regroupe les meshes par collection.
    Les hiérarchies d'empties à échelles compensées (ex. 0.0054 x 100) cassent l'export FBX.
    """
    scene = bpy.context.scene
    meshes = [ob for ob in scene.objects if ob.type == 'MESH']
    mondes = {ob: ob.matrix_world.copy() for ob in meshes}

    for ob in meshes:
        if ob.data.users > 1:            # données partagées : copie avant d'appliquer la transformation
            ob.data = ob.data.copy()
        monde = mondes[ob]
        ob.parent = None
        loc, rot, ech = monde.decompose()
        lineaire = Matrix.LocRotScale(None, rot, ech)
        ob.data.transform(lineaire)
        if lineaire.determinant() < 0:   # échelle négative : les normales sont inversées
            ob.data.flip_normals()
        ob.matrix_world = Matrix.Translation(loc)

    for ob in [o for o in scene.objects if o.type == 'EMPTY']:
        bpy.data.objects.remove(ob, do_unlink=True)

    groupes = {}
    for ob in meshes:
        nom = ob.users_collection[0].name if ob.users_collection else "Divers"
        if nom not in groupes:
            vide = bpy.data.objects.new(nom, None)
            scene.collection.objects.link(vide)
            groupes[nom] = vide
        ob.parent = groupes[nom]          # empty à l'origine : la position monde ne change pas
    print(f"[export] Hiérarchie aplatie : {len(meshes)} meshes répartis en {len(groupes)} groupes")


def triangles(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def ratio_objet(t, facteur):
    """Ratio de simplification d'un objet de t triangles pour un facteur global donné."""
    if t <= TRIS_INTOUCHABLES:
        return 1.0
    cible = max(TRIS_INTOUCHABLES, t * facteur)
    return max(min(cible / t, 1.0), RATIO_MIN)


def triangles_evalues(ob):
    """Nombre de triangles après application des modificateurs."""
    evalue = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = evalue.to_mesh()
    t = sum(len(p.vertices) - 2 for p in mesh.polygons)
    evalue.to_mesh_clear()
    return t


def fusionner_sommets(ob):
    """Fusionne les sommets superposés ; renvoie la part de sommets supprimés."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    n = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=DISTANCE_FUSION)
    supprimes = (n - len(bm.verts)) / n if n else 0.0
    bm.to_mesh(ob.data)
    bm.free()
    return supprimes


def ajouter_decimation():
    """Ajoute un Decimate aux meshes lourds pour tenir le budget ; renvoie (avant, après)."""
    objets = []
    avant = 0
    for ob in bpy.context.scene.objects:
        if ob.type != 'MESH':
            continue
        t = triangles(ob)
        avant += t
        if fusionner_sommets(ob) > SEUIL_DOUBLONS and t > TRIS_INTOUCHABLES:
            # Faces empilées en double : on essaie la fusion des faces coplanaires (architecture)
            mod = ob.modifiers.new("Decimate_Unity", 'DECIMATE')
            mod.decimate_type = 'DISSOLVE'
            mod.angle_limit = math.radians(ANGLE_PLANAR)
            t_planar = triangles_evalues(ob)
            if t_planar < t * 0.5:
                # Le Planar crée de grands n-gones qu'Unity rejette parfois (auto-intersection) : on triangule
                tri = ob.modifiers.new("Triangulate_Unity", 'TRIANGULATE')
                tri.quad_method = 'BEAUTY'
                tri.ngon_method = 'BEAUTY'
                print(f"[export] {ob.name} : faces en double -> mode Planar ({t} -> {t_planar})")
                continue
            ob.modifiers.remove(mod)      # objet courbe : le Planar ne sert à rien, on passe au Collapse
        objets.append((ob, t))

    # Recherche par dichotomie du facteur global qui respecte le budget
    bas, haut = 0.0, 1.0
    for _ in range(40):
        milieu = (bas + haut) / 2
        total = sum(t * ratio_objet(t, milieu) for _, t in objets)
        if total > BUDGET_TRIANGLES:
            haut = milieu
        else:
            bas = milieu
    facteur = bas

    apres = 0
    for ob, t in objets:
        ratio = ratio_objet(t, facteur)
        apres += int(t * ratio)
        if ratio >= 1.0:
            continue
        mod = ob.modifiers.new("Decimate_Unity", 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
    print(f"[export] Facteur global de simplification : {facteur:.3f}")
    return avant, apres


def sauver_textures(dossier):
    """Écrit les images empaquetées dans le dossier Textures et y repointe les chemins."""
    dossier_tex = os.path.join(dossier, "Textures")
    os.makedirs(dossier_tex, exist_ok=True)
    noms = set()
    for im in bpy.data.images:
        if im.type != 'IMAGE' or (not im.packed_file and not im.has_data):
            continue
        ext = ".jpg" if im.file_format == 'JPEG' else ".png"
        base = bpy.path.clean_name(im.name)
        nom, i = base, 1
        while nom.lower() in noms:
            nom, i = f"{base}_{i}", i + 1
        noms.add(nom.lower())
        chemin = os.path.join(dossier_tex, nom + ext)
        im.filepath_raw = chemin
        im.file_format = 'JPEG' if ext == ".jpg" else 'PNG'
        im.save()
        if im.packed_file:
            im.unpack(method='REMOVE')
    print(f"[export] {len(noms)} textures écrites dans {dossier_tex}")


aplatir_hierarchie()
if sans_simplification:
    avant = apres = sum(triangles(ob) for ob in bpy.context.scene.objects if ob.type == 'MESH')
else:
    avant, apres = ajouter_decimation()
print(f"[export] Triangles : {avant:,} -> ~{apres:,} après simplification".replace(",", " "))

if dry_run or dossier_sortie is None:
    print("[export] Dry-run : aucun fichier écrit.")
else:
    os.makedirs(dossier_sortie, exist_ok=True)
    sauver_textures(dossier_sortie)
    chemin_fbx = os.path.join(dossier_sortie, NOM_FBX)
    bpy.ops.export_scene.fbx(
        filepath=chemin_fbx,
        object_types={'MESH', 'EMPTY'},
        use_mesh_modifiers=True,          # applique les Decimate à l'export
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y',   # repère Unity
        bake_space_transform=True,
        mesh_smooth_type='FACE',
        path_mode='RELATIVE',
        embed_textures=False,
    )
    print(f"[export] FBX écrit : {chemin_fbx}")
