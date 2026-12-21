using UnityEngine;

namespace AH16N {
    // A fixed, breakable connection. Project only the solver error left after a
    // physics step. The mass, forces, colliders and failure limits stay native.
    internal static class RigidMount {
        internal static ConfigurableJoint Fit(FixedJoint source) {
            var joint=source.gameObject.AddComponent<ConfigurableJoint>();
            joint.autoConfigureConnectedAnchor=false;
            joint.connectedBody=source.connectedBody;
            joint.anchor=source.anchor;
            joint.connectedAnchor=source.connectedAnchor;
            joint.xMotion=joint.yMotion=joint.zMotion=ConfigurableJointMotion.Locked;
            joint.angularXMotion=joint.angularYMotion=joint.angularZMotion=ConfigurableJointMotion.Locked;
            joint.massScale=source.massScale;
            joint.connectedMassScale=source.connectedMassScale;
            joint.enableCollision=source.enableCollision;
            joint.enablePreprocessing=source.enablePreprocessing;
            joint.breakForce=source.breakForce;
            joint.breakTorque=source.breakTorque;
            joint.projectionDistance=.00015f;
            joint.projectionAngle=.015f;
            joint.projectionMode=JointProjectionMode.PositionAndRotation;
            return joint;
        }
    }
}
