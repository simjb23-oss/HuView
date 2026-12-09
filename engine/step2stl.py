# step2stl: STEP(STP) · IGES(IGS) -> 바이너리 STL 변환 (휴뷰 3D 추가기능용). 읽기만 하고 네트워크는 쓰지 않는다.
# 사용: step2stl.exe <입력.stp|.igs> <출력.stl> [정밀도(기본 크기/500)]
import os
import sys
from OCP.STEPControl import STEPControl_Reader
from OCP.IGESControl import IGESControl_Reader
from OCP.IFSelect import IFSelect_RetDone
from OCP.BRepMesh import BRepMesh_IncrementalMesh
from OCP.StlAPI import StlAPI_Writer
from OCP.Bnd import Bnd_Box
from OCP.BRepBndLib import BRepBndLib


def main():
    if len(sys.argv) < 3:
        print("사용: step2stl <입력.stp|.igs> <출력.stl> [정밀도]")
        return 2
    src, dst = sys.argv[1], sys.argv[2]
    iges = os.path.splitext(src)[1].lower() in (".igs", ".iges")
    reader = IGESControl_Reader() if iges else STEPControl_Reader()
    if reader.ReadFile(src) != IFSelect_RetDone:
        print(("IGES" if iges else "STEP") + " 파일을 읽지 못했습니다")
        return 3
    reader.TransferRoots()
    shape = reader.OneShape()
    if shape.IsNull():
        print("모델이 비어 있습니다")
        return 4
    box = Bnd_Box()
    BRepBndLib.Add_s(shape, box)
    xmin, ymin, zmin = box.CornerMin().X(), box.CornerMin().Y(), box.CornerMin().Z()
    xmax, ymax, zmax = box.CornerMax().X(), box.CornerMax().Y(), box.CornerMax().Z()
    size = max(xmax - xmin, ymax - ymin, zmax - zmin, 1e-6)
    deflection = float(sys.argv[3]) if len(sys.argv) > 3 else size / 500.0
    BRepMesh_IncrementalMesh(shape, deflection, False, 0.5, True)
    writer = StlAPI_Writer()
    writer.ASCIIMode = False
    if not writer.Write(shape, dst):
        print("STL 저장에 실패했습니다")
        return 5
    print("OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
